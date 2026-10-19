// kanban/completed/ss_multi-task-round-draws.md WI-6 — the multi-task witnesses
// for the read side. One F3B (tasksPerRound: 3) prescription, built through the
// Competition aggregate's own decide functions against a FakeEventStore, read
// by GET /draw-diagnostics, GET /competition and GET /draw-matrix. The field is
// arranged so the protected pair is co-grouped in task-round C only: A and B
// split it, C (minimum 8) cannot.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

using Soarscore.Application.Tests.Shared.Competitions;
using FakeEventStore = Soarscore.Application.Tests.Shared.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class MultiTaskRoundQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 8, 9, 0, 0, TimeSpan.Zero);

    private static void Append<TEvent>(FakeEventStore store, CompetitionId competitionId, Func<Competition, Result<TEvent>> decide)
        where TEvent : CompetitionEvent
    {
        var read = store.ReadStreamAsync(competitionId.Value, 0).GetAwaiter().GetResult();
        var competition = read.Value.Select(r => r.Event).Aggregate(
            (Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;

        var decided = decide(competition);
        decided.IsSuccess.Should().BeTrue(decided.Code);
        store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(read.Value.Count), TestActor.Value, [decided.Value])
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Twelve F3B pilots, a protected pair (field[0], field[1]), and one drawn
    /// round of three task-rounds: A as 6+6 (minimum 5), B as 3+3+3+3 (minimum
    /// 3), C as one group of 12 (minimum 8). Pair members sit in separate A and
    /// B groups, so they meet only in C.
    /// </summary>
    private static (FakeEventStore Store, CompetitionId CompetitionId, ImmutableArray<CompetitorId> Field)
        SeedF3BWithProtectedPairInTaskRoundC()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var definition = SeedF3B.Definition;
        var created = new CompetitionCreated(
            id, "F3B Multi-task Query Test", "Auckland", new DateOnly(2026, 10, 8), new DateOnly(2026, 10, 9),
            "1", new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-synthetic",
                SourceVersion = definition.Version!,
                AdoptedAt = Now,
            }, Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created]).GetAwaiter().GetResult();

        var field = ImmutableArray.CreateBuilder<CompetitorId>();
        for (var i = 0; i < 12; i++)
        {
            var competitorId = CompetitorId.New();
            field.Add(competitorId);
            Append(store, id, competition => competition.RegisterCompetitor(competitorId, PersonId.New(), Now));
        }
        var c = field.ToImmutable();

        Append(store, id, competition => competition.DefineProtectionGroup(ProtectionGroupId.New(), "Helpers", Now));
        Append(store, id, competition => competition.AddProtectionGroupMember(c[0], competition.ProtectionGroups[0].Id, Now));
        Append(store, id, competition => competition.AddProtectionGroupMember(c[1], competition.ProtectionGroups[0].Id, Now));

        CompetitorId[][] aGroups = [[c[0], c[2], c[3], c[4], c[5], c[6]], [c[1], c[7], c[8], c[9], c[10], c[11]]];
        CompetitorId[][] bGroups = [[c[0], c[2], c[3]], [c[1], c[4], c[5]], [c[6], c[7], c[8]], [c[9], c[10], c[11]]];
        CompetitorId[][] cGroups = [c.ToArray()];

        Append(store, id, competition => competition.PrescribeDraw(
            [new PrescribedRound(null, [], [
                new PrescribedTaskRound([.. aGroups.Select(g => new PrescribedGroup(g))]),
                new PrescribedTaskRound([.. bGroups.Select(g => new PrescribedGroup(g))]),
                new PrescribedTaskRound([.. cGroups.Select(g => new PrescribedGroup(g))]),
            ])],
            "CD", Now));

        return (store, id, c);
    }

    [Fact]
    public async Task Draw_diagnostics_report_a_protected_pair_co_grouped_in_one_task_round_as_one_row_with_that_ordinal()
    {
        var (store, competitionId, _) = SeedF3BWithProtectedPairInTaskRoundC();
        var handler = new GetDrawProtectionDiagnosticsHandler(store);

        var result = await handler.HandleAsync(
            new GetDrawProtectionDiagnostics(competitionId), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var violation = result.Value.Violations.Should().ContainSingle().Subject;
        violation.PhaseOrdinal.Should().Be(0);
        violation.RoundOrdinal.Should().Be(1);
        violation.TaskRoundOrdinal.Should().Be(3);
        violation.GroupOrdinal.Should().Be(1);
    }

    [Fact]
    public async Task Competition_view_counts_every_task_round_co_location_not_one_per_round()
    {
        var (store, competitionId, _) = SeedF3BWithProtectedPairInTaskRoundC();
        var handler = new GetCompetitionHandler(store);

        var result = await handler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);

        // A: two groups of 6 → 2 × 15 pairs. B: four groups of 3 → 4 × 3 pairs.
        // C: one group of 12 → 66 pairs. Total co-locations across the three task-rounds.
        result.IsSuccess.Should().BeTrue();
        result.Value.PairwiseCoOccurrence.Sum(e => e.Count).Should().Be(30 + 12 + 66);
    }

    [Fact]
    public async Task Draw_matrix_stats_count_per_task_round_co_location_over_the_undirected_universe()
    {
        var (store, competitionId, _) = SeedF3BWithProtectedPairInTaskRoundC();
        var handler = new GetDrawMatrixHandler(store);

        var result = await handler.HandleAsync(new GetDrawMatrix(competitionId), TestContext.Current.CancellationToken);

        // 12 pilots → 66 unordered pairs in the gap-filled universe; the
        // weighted distribution sums to the same 108 task-round co-locations.
        result.IsSuccess.Should().BeTrue();
        result.Value.Distribution.Sum(entry => entry.Count).Should().Be(66);
        result.Value.Distribution.Sum(entry => entry.Meetings * entry.Count).Should().Be(30 + 12 + 66);
        result.Value.Groups.Select(g => g.TaskRoundOrdinal).Should().Equal(1, 1, 2, 2, 2, 2, 3);
    }
}

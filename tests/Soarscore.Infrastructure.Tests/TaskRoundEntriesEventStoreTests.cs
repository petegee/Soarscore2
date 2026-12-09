// kanban/completed/ui_task-round-entries-read.md — the Test plan's
// store-backed case (corrected 2026-10-26: handler-level, not HTTP-shaped —
// this project does not reference the Api). A task-round is written through
// the real write handlers into the real store, then GetTaskRoundEntriesHandler
// and GetEntryHandler are run against fixture.EventStore and
// fixture.EntryQuery: every element of the batch read must equal its
// single-Entry read field for field (the Equivalence invariant), with
// structural equality and strict ordering of Flights, Measurements and
// Amendments — record == compares ImmutableArray by reference, so it would
// prove nothing here.
//
// The task-round is shaped to make the store do real work: two drawn groups
// (12 F5J pilots, literal MinPerGroup 6), a Filler entry beside the drawn
// pilots, an amended flight time, an annulled entry, an entry with no flight,
// and a noise entry one round over. Completeness against the index and the
// D5 order are checked too, because they are cheap once the world exists.
//
// multi-backend-deployment.md WI-6's shape: written once against
// IStoreFixture, one concrete subclass per backend at the foot of the file;
// only the Postgres subclass carries Trait("Category", "Storage").

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class TaskRoundEntriesEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<CompetitionId> CreateCompetitionAsync(string slug)
    {
        var published = await new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new PublishClassDefinition(F5JDefinition), Ct);
        published.IsSuccess.Should().BeTrue();

        var created = await new CreateCompetitionHandler(fixture.EventStore, TimeProvider.System, new SystemCurrentUser())
            .HandleAsync(
                new CreateCompetition($"Task-round entries {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), published.Value),
                Ct);
        created.IsSuccess.Should().BeTrue($"{created.Code}: {created.Message}");
        return created.Value;
    }

    private async Task RegisterCompetitorAsync(CompetitionId competitionId, string email)
    {
        var person = await new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null), Ct);
        person.IsSuccess.Should().BeTrue();

        var competitor = await new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new RegisterCompetitor(competitionId, person.Value), Ct);
        competitor.IsSuccess.Should().BeTrue();
    }

    private async Task<EntryId> OpenEntryAsync(
        CompetitionId competitionId, int round, GroupId groupRef, CompetitorId competitorRef, ReflightRole role = ReflightRole.Original)
    {
        // Phase.Ordinal is 0 for the first phase drawn; round and task-round are 1-based.
        var opened = await new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new OpenEntry(competitionId, 0, round, 1, groupRef, competitorRef, role), Ct);
        opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
        return opened.Value;
    }

    private async Task FlyAsync(EntryId entryId, decimal flightTime)
    {
        var flight = await new OpenFlightHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new OpenFlight(entryId), Ct);
        flight.IsSuccess.Should().BeTrue($"{flight.Code}: {flight.Message}");

        var captured = await new CaptureMeasurementHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new CaptureMeasurement(entryId, 1, "flightTime", MeasuredValue.Of(flightTime)), Ct);
        captured.IsSuccess.Should().BeTrue($"{captured.Code}: {captured.Message}");
    }

    [Fact]
    public async Task Every_task_round_entry_equals_its_single_entry_read_through_the_real_store()
    {
        var slug = Guid.NewGuid().ToString("N");
        var competitionId = await CreateCompetitionAsync(slug);
        foreach (var i in Enumerable.Range(0, 12))
        {
            await RegisterCompetitorAsync(competitionId, $"pilot-tre-{slug}-{i}@example.com");
        }

        (await new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new DrawPhase(competitionId, 2), Ct)).IsSuccess.Should().BeTrue();
        (await new AcceptDrawHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(competitionId), Ct)).IsSuccess.Should().BeTrue();

        var competition = (await new GetCompetitionHandler(fixture.EventStore).HandleAsync(new GetCompetition(competitionId), Ct)).Value.Competition;
        var round1 = competition.Phases.Single().Rounds.Single(r => r.Ordinal == 1).TaskRounds.Single();
        var round2 = competition.Phases.Single().Rounds.Single(r => r.Ordinal == 2).TaskRounds.Single();
        var group1 = round1.Groups.Single(g => g.Ordinal == 1);
        var group2 = round1.Groups.Single(g => g.Ordinal == 2);

        // Every drawn pilot of round 1 flies, except the last of group 2, who
        // has an Entry but no flight yet.
        var opened = new List<EntryId>();
        var flightTime = 300m;
        foreach (var group in new[] { group1, group2 })
        {
            foreach (var competitorRef in group.CompetitorRefs)
            {
                var entryId = await OpenEntryAsync(competitionId, 1, group.Id, competitorRef);
                opened.Add(entryId);
                if (competitorRef != group2.CompetitorRefs[^1])
                {
                    await FlyAsync(entryId, flightTime++);
                }
            }
        }

        // A filler from group 2 flies again with group 1 (reflight-role opens
        // relax the drawn check).
        var filler = await OpenEntryAsync(competitionId, 1, group1.Id, group2.CompetitorRefs[0], ReflightRole.Filler);
        opened.Add(filler);
        await FlyAsync(filler, 450m);

        // A corrected flight time: the original and the amendment both ride.
        var amended = await new AmendMeasurementHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AmendMeasurement(opened[0], 1, "flightTime", MeasuredValue.Of(412m), "mistyped", "the contest director"), Ct);
        amended.IsSuccess.Should().BeTrue($"{amended.Code}: {amended.Message}");

        // An annulled entry is still part of the task-round.
        var annulled = await new AnnulEntryHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AnnulEntry(opened[1], "re-flew under protest", "the jury"), Ct);
        annulled.IsSuccess.Should().BeTrue($"{annulled.Code}: {annulled.Message}");

        // Noise one round over: never part of round 1's read.
        await OpenEntryAsync(competitionId, 2, round2.Groups[0].Id, round2.Groups[0].CompetitorRefs[0]);

        var handler = new GetTaskRoundEntriesHandler(fixture.EventStore, fixture.EntryQuery);
        var result = await handler.HandleAsync(new GetTaskRoundEntries(competitionId, 0, 1, 1, null), Ct);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");

        // Completeness: exactly the index's Entries for the coordinate.
        var indexed = await fixture.EntryQuery.FindAsync(competitionId, 0, 1, 1, null, null, cancellationToken: Ct);
        result.Value.Select(e => e.Id).Should().BeEquivalentTo(indexed.Select(e => e.Id));
        result.Value.Select(e => e.Id).Should().BeEquivalentTo(opened);

        // Equivalence: each element is its GET /entry view, field for field.
        var single = new GetEntryHandler(fixture.EventStore);
        foreach (var element in result.Value)
        {
            var expected = await single.HandleAsync(new GetEntry(element.Id), Ct);
            expected.IsSuccess.Should().BeTrue();
            element.Should().BeEquivalentTo(expected.Value, o => o.ComparingRecordsByMembers().WithStrictOrdering());
        }

        result.Value.Single(e => e.Id == opened[0]).Flights.Single().Measurements.Single().Amendments.Should().ContainSingle();
        result.Value.Single(e => e.Id == opened[1]).Annulment.Should().NotBeNull();

        // D5: group ordinal, competitor number, role, EntryId.
        var numbers = competition.Competitors.ToDictionary(c => c.Id, c => c.CompetitorNumber);
        var ordinals = round1.Groups.ToDictionary(g => g.Id, g => g.Ordinal);
        result.Value.Select(e => e.Id).Should().Equal(
            result.Value
                .OrderBy(e => ordinals[e.GroupRef])
                .ThenBy(e => numbers[e.CompetitorRef])
                .ThenBy(e => (int)e.Role)
                .ThenBy(e => e.Id.Value)
                .Select(e => e.Id));

        // D6: the group filter is a slice of the unfiltered read.
        var group2Only = await handler.HandleAsync(new GetTaskRoundEntries(competitionId, 0, 1, 1, group2.Id), Ct);
        group2Only.IsSuccess.Should().BeTrue();
        group2Only.Value.Select(e => e.Id).Should().Equal(
            result.Value.Where(e => e.GroupRef == group2.Id).Select(e => e.Id));
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresTaskRoundEntriesEventStoreTests(PostgresFixture fixture) : TaskRoundEntriesEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteTaskRoundEntriesEventStoreTests(SqliteFixture fixture) : TaskRoundEntriesEventStoreTests<SqliteFixture>(fixture);

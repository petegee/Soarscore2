// kanban/completed/ss_multi-task-round-draws.md WI-6 — the multi-task sweep of
// the Competition decide functions. Each test draws one F3B round (three
// task-rounds: A, B, C in definition order) and checks that the operation
// touches only the task-round it addresses, or that a task-round ordinal is
// resolved against the right task-round.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class MultiTaskRoundDecideTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 8, 9, 0, 0, TimeSpan.Zero);

    private static (Competition Competition, ImmutableArray<CompetitorId> Field) DrawnF3BRound()
    {
        var definition = SeedF3B.Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "F3B Multi-task Sweep", "Nowhere",
            new DateOnly(2026, 10, 8), new DateOnly(2026, 10, 9),
            "1.0.0", new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-abc123",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            }, Now));

        var field = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 12))
        {
            var id = CompetitorId.New();
            field.Add(id);
            competition = competition.Apply(competition.RegisterCompetitor(id, PersonId.New(), Now).Value);
        }
        var c = field.ToImmutable();

        CompetitorId[][] aGroups = [[c[0], c[1], c[2], c[3], c[4], c[5]], [c[6], c[7], c[8], c[9], c[10], c[11]]];
        CompetitorId[][] bGroups = [[c[0], c[1], c[2]], [c[3], c[4], c[5]], [c[6], c[7], c[8]], [c[9], c[10], c[11]]];
        CompetitorId[][] cGroups = [[.. c]];

        var drawn = competition.PrescribeDraw(
            [new PrescribedRound(null, [], [
                new PrescribedTaskRound([.. aGroups.Select(g => new PrescribedGroup(g))]),
                new PrescribedTaskRound([.. bGroups.Select(g => new PrescribedGroup(g))]),
                new PrescribedTaskRound([.. cGroups.Select(g => new PrescribedGroup(g))]),
            ])],
            "CD", Now);
        drawn.IsSuccess.Should().BeTrue(drawn.Code);
        competition = competition.Apply(drawn.Value);
        competition = competition.Apply(competition.BindParameter("minNewGroup", MeasuredValue.Of(2m), "cd", Now).Value);
        competition = competition.Apply(competition.AcceptDraw(Now).Value);

        return (competition, c);
    }

    private static ImmutableArray<TaskRoundState> States(Competition competition) =>
        [.. competition.Phases[0].Rounds[0].TaskRounds.Select(tr => tr.State)];

    [Fact]
    public void Accepting_a_multi_task_draw_succeeds_and_marks_the_phase_accepted()
    {
        var (competition, _) = DrawnF3BRound();

        competition.Phases[0].Draw.Status.Should().Be("accepted");
    }

    [Fact]
    public void Completing_task_round_2_leaves_its_sibling_task_rounds_drawn()
    {
        var (competition, _) = DrawnF3BRound();

        var completed = competition.CompleteTaskRound(0, 1, 2, Now);

        completed.IsSuccess.Should().BeTrue(completed.Code);
        competition = competition.Apply(completed.Value);
        States(competition).Should().Equal(TaskRoundState.Drawn, TaskRoundState.Complete, TaskRoundState.Drawn);
    }

    [Fact]
    public void Annulling_then_reopening_task_round_3_touches_only_task_round_3()
    {
        var (competition, _) = DrawnF3BRound();

        var annulled = competition.AnnulTaskRound(0, 1, 3, "Read out and found faulty", Now);
        annulled.IsSuccess.Should().BeTrue(annulled.Code);
        competition = competition.Apply(annulled.Value);
        States(competition).Should().Equal(TaskRoundState.Drawn, TaskRoundState.Drawn, TaskRoundState.Annulled);

        var reopened = competition.ReopenTaskRound(0, 1, 3, "Annulled in error", Now);
        reopened.IsSuccess.Should().BeTrue(reopened.Code);
        competition = competition.Apply(reopened.Value);
        States(competition).Should().Equal(TaskRoundState.Drawn, TaskRoundState.Drawn, TaskRoundState.Drawn);
    }

    [Fact]
    public void Opening_an_entry_resolves_its_group_within_the_addressed_task_round_only()
    {
        var (competition, c) = DrawnF3BRound();
        var taskRounds = competition.Phases[0].Rounds[0].TaskRounds;
        var taskRoundAGroup = taskRounds[0].Groups[0].Id;
        var taskRoundCGroup = taskRounds[2].Groups[0].Id;

        var misaddressed = competition.OpenEntry(EntryId.New(), 0, 1, 3, taskRoundAGroup, c[0], ReflightRole.Original, Now);
        misaddressed.IsFailure.Should().BeTrue();
        misaddressed.Code.Should().Be("openEntry.groupNotFound");

        var opened = competition.OpenEntry(EntryId.New(), 0, 1, 3, taskRoundCGroup, c[0], ReflightRole.Original, Now);
        opened.IsSuccess.Should().BeTrue(opened.Code);
    }

    [Fact]
    public void Appending_a_reflight_group_to_task_round_2_adds_it_to_that_task_round_only()
    {
        var (competition, c) = DrawnF3BRound();

        var appended = competition.AppendReflightGroup(0, 1, 2, [c[0], c[1]], "CD ruling: protest after read-out", Now);

        appended.IsSuccess.Should().BeTrue(appended.Code);
        competition = competition.Apply(appended.Value);
        var taskRounds = competition.Phases[0].Rounds[0].TaskRounds;
        taskRounds.Select(tr => tr.Groups.Length).Should().Equal(2, 5, 1);
    }

    [Fact]
    public void Recording_a_zeroing_penalty_coordinates_on_task_round_3_and_refuses_a_missing_ordinal()
    {
        var (competition, c) = DrawnF3BRound();

        var penalty = new Penalty
        {
            InfractionType = "nonConformingWinch",
            Scope = PenaltyScope.TaskRound,
            CompetitorRef = c[0],
            TaskRound = new TaskRoundCoordinate(0, 1, 3),
        };
        competition.RecordPenalty(penalty).IsSuccess.Should().BeTrue();

        var missing = competition.RecordPenalty(penalty with { TaskRound = new TaskRoundCoordinate(0, 1, 4) });
        missing.IsFailure.Should().BeTrue();
        missing.Code.Should().Be("recordPenalty.taskRoundNotFound");
    }

    [Fact]
    public void Finalise_counts_a_round_fully_flown_only_when_all_of_its_task_rounds_are_complete()
    {
        var (competition, _) = DrawnF3BRound();
        var declared = ImmutableArray.Create(new DeclaredResult
        {
            CompetitorRef = CompetitorId.New(),
            Aggregate = 1000m,
            Placing = 1,
            Promoted = false,
        });

        competition = competition.Apply(competition.CompleteTaskRound(0, 1, 1, Now).Value);
        var partlyFlown = competition.Finalise(declared, [], "CD Jane", Now);
        partlyFlown.IsFailure.Should().BeTrue();
        partlyFlown.Code.Should().Be("finalise.notEnoughRounds");

        competition = competition.Apply(competition.CompleteTaskRound(0, 1, 2, Now).Value);
        competition = competition.Apply(competition.CompleteTaskRound(0, 1, 3, Now).Value);
        var fullyFlown = competition.Finalise(declared, [], "CD Jane", Now);
        fullyFlown.IsSuccess.Should().BeTrue(fullyFlown.Code);
    }
}

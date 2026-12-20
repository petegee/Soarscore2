// Draw and prescription boundaries: which round a refusal names, and the requested-size edges.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class CompetitionDrawMessageAndBoundaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Draw Boundary Test Comp", "Nowhere",
            new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    private static ClassDefinition WithFirstTaskGroup(ClassDefinition definition, GroupConstraint group)
    {
        var phase = definition.Phases[0];
        var tasks = phase.Tasks.Select((t, index) => index == 0 ? t with { Group = group } : t);
        return definition with { Phases = [phase with { Tasks = [.. tasks] }] };
    }

    private static ImmutableArray<CompetitorId> EligibleField(Competition competition) =>
        [.. competition.Competitors.Where(c => c.WithdrawnAt is null).Select(c => c.Id)];

    private static PrescribedTaskRound Whole(ImmutableArray<CompetitorId> field) => new([new PrescribedGroup(field)]);

    [Fact]
    public void A_second_round_with_a_TaskRounds_arm_on_a_single_task_phase_is_refused_naming_round_2()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);
        var field = EligibleField(competition);
        var good = new PrescribedRound(null, [new PrescribedGroup(field)]);
        var bad = new PrescribedRound(null, [new PrescribedGroup(field)], [Whole(field)]);

        var result = competition.PrescribeDraw([good, bad], "CD", Now);

        result.Code.Should().Be("prescribeDraw.taskRoundsNotPermitted");
        result.Message.Should().StartWith("Round 2:");
    }

    [Fact]
    public void A_second_round_with_only_Groups_on_a_multi_task_phase_is_refused_naming_round_2()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var field = EligibleField(competition);
        var good = new PrescribedRound(null, [], [Whole(field), Whole(field), Whole(field)]);
        var bad = new PrescribedRound(null, [new PrescribedGroup(field)]);

        var result = competition.PrescribeDraw([good, bad], "CD", Now);

        result.Code.Should().Be("prescribeDraw.taskRoundsRequired");
        result.Message.Should().StartWith("Round 2:");
    }

    [Fact]
    public void A_second_round_with_both_arms_on_a_multi_task_phase_is_refused_naming_round_2()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var field = EligibleField(competition);
        var good = new PrescribedRound(null, [], [Whole(field), Whole(field), Whole(field)]);
        var bad = new PrescribedRound(null, [new PrescribedGroup(field)], [Whole(field), Whole(field), Whole(field)]);

        var result = competition.PrescribeDraw([good, bad], "CD", Now);

        result.Code.Should().Be("prescribeDraw.taskRoundsNotPermitted");
        result.Message.Should().StartWith("Round 2:");
    }

    [Fact]
    public void A_second_round_with_the_wrong_task_round_count_is_refused_naming_round_2()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var field = EligibleField(competition);
        var good = new PrescribedRound(null, [], [Whole(field), Whole(field), Whole(field)]);
        var bad = new PrescribedRound(null, [], [Whole(field), Whole(field)]);

        var result = competition.PrescribeDraw([good, bad], "CD", Now);

        result.Code.Should().Be("prescribeDraw.taskRoundCountMismatch");
        result.Message.Should().StartWith("Round 2:");
    }

    [Fact]
    public void A_bad_group_size_in_round_2_names_round_2_not_round_1()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.DrawPhase(2, [], Now, targetGroupSizes: [null, 1]);

        result.Code.Should().Be("drawPhase.targetGroupSizesEntryInvalid");
        result.Message.Should().StartWith("Round 2 (");
    }

    [Fact]
    public void A_bad_group_size_in_round_2_of_a_multi_task_phase_names_round_2_task_round_1()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(2, [], Now, targetGroupSizes: [null, null, null, 1, null, null]);

        result.Code.Should().Be("drawPhase.targetGroupSizesEntryInvalid");
        result.Message.Should().StartWith("Round 2, task-round 1 (");
    }

    [Fact]
    public void An_operational_group_size_equal_to_the_field_is_an_operational_group_not_a_too_large_one()
    {
        var competition = CompetitionAdopting(SeedNzNAles123.Definition, 9);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 9);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Advisories.Should().ContainSingle().Which.Code.Should().Be("drawPhase.operationalGroups");
        result.Value.Rounds[0].TaskRounds[0].Groups.Should().ContainSingle();
    }

    [Fact]
    public void An_operational_group_size_above_the_field_draws_one_group_with_a_too_large_warning()
    {
        var competition = CompetitionAdopting(SeedNzNAles123.Definition, 9);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 10);

        result.IsSuccess.Should().BeTrue(result.Code);
        var warning = result.Advisories.Should().ContainSingle().Subject;
        warning.Code.Should().Be("drawPhase.targetGroupSizeTooLarge");
        warning.Message.Should().Contain("(10)").And.Contain("(9)");
        result.Value.Rounds[0].TaskRounds[0].Groups.Should().ContainSingle()
            .Which.CompetitorRefs.Length.Should().Be(9);
    }

    [Fact]
    public void A_requested_size_above_the_field_under_a_SHOULD_minimum_warns_that_the_field_is_too_small()
    {
        var definition = WithFirstTaskGroup(SeedF3J.Definition, new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should });
        var competition = CompetitionAdopting(definition, 7);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 8);

        result.IsSuccess.Should().BeTrue(result.Code);
        var warning = result.Advisories.Should().ContainSingle().Subject;
        warning.Code.Should().Be("drawPhase.fieldTooSmall");
        warning.Message.Should().Contain("(7)").And.Contain("(8)");
    }

    [Fact]
    public void A_requested_size_above_the_field_under_a_SHALL_minimum_refuses_with_fieldTooSmall()
    {
        var definition = WithFirstTaskGroup(SeedF3J.Definition, new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Shall });
        var competition = CompetitionAdopting(definition, 7);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 8);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.fieldTooSmall");
    }
}

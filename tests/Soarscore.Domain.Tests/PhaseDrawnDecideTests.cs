using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Decide tests for <see cref="Competition.DrawPhase"/>, driven on real seed-corpus
/// ClassDefinitions wherever the corpus has the shape.</summary>
public class PhaseDrawnDecideTests
{
    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var at = DateTimeOffset.UtcNow;
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = at,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Draw Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, at);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), at);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    /// <summary>F3J's TaskD (Group.MinPerGroup = 6) with the constraint swapped to an unbound Param — an F5K-shaped fixture, isolated from F5K's own catalogue-choice composition so this exercises only the parameter-resolution path.</summary>
    private static ClassDefinition WithUnboundMinPerGroup(ClassDefinition definition)
    {
        var phase = definition.Phases[0];
        var task = phase.Tasks[0] with { Group = new GroupConstraint { MinPerGroup = NumberOrParam.Param("minPerGroup") } };
        return definition with { Phases = [phase with { Tasks = [task] }] };
    }

    /// <summary>Replaces one task's Group constraint, leaving every other task of the first phase as the corpus defines it.</summary>
    private static ClassDefinition WithTaskGroup(ClassDefinition definition, string taskCode, GroupConstraint group)
    {
        var phase = definition.Phases[0];
        var tasks = phase.Tasks.Select(t => t.Code == taskCode ? t with { Group = group } : t);
        return definition with { Phases = [phase with { Tasks = [.. tasks] }] };
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_fixed_sequence_resolves_each_round_to_its_tasks_in_definition_order()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.ResolveSchedule(2, [], "drawPhase");

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.TasksPerRound.Should().Be(3);
        result.Value.TaskRefsByTaskRound.Should().Equal("A", "B", "C", "A", "B", "C");
        result.Value.MinPerGroupByTaskRound.Should().Equal(5, 3, 8, 5, 3, 8);
        result.Value.EnforcementByTaskRound.Should().AllBeEquivalentTo(MinEnforcement.Should);
        result.Value.HasGroupByTaskRound.Should().AllBeEquivalentTo(true);
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_fixed_sequence_with_a_task_selection_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.ResolveSchedule(1, ["A"], "drawPhase");

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionNotPermitted");
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_fixed_sequence_declaring_a_different_task_count_fails_as_unsupported()
    {
        var phase = SeedF3B.Definition.Phases[0];
        var definition = SeedF3B.Definition with { Phases = [phase with { Tasks = [phase.Tasks[0], phase.Tasks[1]] }] };
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.ResolveSchedule(1, [], "drawPhase");

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.unsupportedRoundComposition");
        result.Message.Should().Contain("flies 3 task(s) per round but declares 2");
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_phase_names_the_task_round_when_a_task_minimum_is_unbound()
    {
        var definition = WithTaskGroup(SeedF3B.Definition, "B", new GroupConstraint { MinPerGroup = NumberOrParam.Param("minPerGroup") });
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.ResolveSchedule(2, [], "drawPhase");

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.parameterUnbound");
        result.Message.Should().StartWith("Round 1, task-round 2 ('B'):");
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_phase_names_the_task_round_when_a_shall_minimum_exceeds_the_field()
    {
        // A doctored Shall minimum of 8 on C; 7 eligible pilots cannot fill one C group.
        var definition = WithTaskGroup(SeedF3B.Definition, "C", new GroupConstraint { MinPerGroup = 8, MinEnforcement = MinEnforcement.Shall });
        var competition = CompetitionAdopting(definition, 7);

        var result = competition.ResolveSchedule(1, [], "drawPhase");

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.fieldTooSmall");
        result.Message.Should().StartWith("Round 1, task-round 3 ('C'):");
    }

    [Fact]
    public void ResolveSchedule_for_F3B_warns_instead_of_refusing_when_the_Speed_minimum_exceeds_the_field()
    {
        // F3B C's minimum is 8 (should); 7 eligible pilots meet A (5) and B (3), so only C warns.
        var competition = CompetitionAdopting(SeedF3B.Definition, 7);

        var result = competition.ResolveSchedule(1, [], "drawPhase");

        result.IsSuccess.Should().BeTrue(result.Code);
        var warning = result.Value.Warnings.Should().ContainSingle().Subject;
        warning.Code.Should().Be("drawPhase.fieldTooSmall");
        warning.Message.Should().StartWith("Round 1, task-round 3 ('C'):");
    }

    [Fact]
    public void ResolveSchedule_for_a_multi_task_phase_warns_through_a_should_minimum_on_one_task_round_only()
    {
        // B's minimum is 6 (should) against a field of 4: B warns through, A and C (shall, 3) do not, so only B's task-round is named.
        var definition = WithTaskGroup(SeedF3B.Definition, "B", new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should });
        definition = WithTaskGroup(definition, "A", new GroupConstraint { MinPerGroup = 3 });
        definition = WithTaskGroup(definition, "C", new GroupConstraint { MinPerGroup = 3 });
        var competition = CompetitionAdopting(definition, 4);

        var result = competition.ResolveSchedule(1, [], "drawPhase");

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.MinPerGroupByTaskRound.Should().Equal(3, 6, 3);
        result.Value.EnforcementByTaskRound.Should().Equal(MinEnforcement.Shall, MinEnforcement.Should, MinEnforcement.Shall);
        result.Value.Warnings.Should().ContainSingle()
            .Which.Code.Should().Be("drawPhase.fieldTooSmall");
        result.Value.Warnings.Single().Message.Should().StartWith("Round 1, task-round 2 ('B'):");
    }

    [Fact]
    public void DrawPhase_with_12_competitors_minPerGroup_6_over_3_rounds_produces_3_rounds_of_2_groups_of_6()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.DrawPhase(3, [], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue();
        result.Value.PhaseOrdinal.Should().Be(0);
        result.Value.Rounds.Length.Should().Be(3);
        result.Value.Rounds.Select(r => r.Ordinal).Should().Equal(1, 2, 3);

        foreach (var round in result.Value.Rounds)
        {
            round.TaskRounds.Length.Should().Be(1);
            var taskRound = round.TaskRounds[0];
            taskRound.Ordinal.Should().Be(1);
            taskRound.TaskRef.Should().Be("D");
            taskRound.State.Should().Be(TaskRoundState.Drawn);
            taskRound.Groups.Length.Should().Be(2);
            taskRound.Groups.Select(g => g.Ordinal).Should().Equal(1, 2);
            taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 6);

            var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToArray();
            placed.Length.Should().Be(12);
            placed.Distinct().Count().Should().Be(12);
        }
    }

    [Fact]
    public void DrawPhase_against_an_already_drawn_phase_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);
        var first = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);
        competition = competition.Apply(first.Value);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.alreadyDrawn");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void DrawPhase_with_zero_or_negative_rounds_fails_with_a_stable_code(int rounds)
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var result = competition.DrawPhase(rounds, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.roundsInvalid");
    }

    [Fact]
    public void DrawPhase_with_rounds_over_the_class_maximum_fails_with_a_stable_code()
    {
        // NZ N: MaxRounds = 3 (NZ.3.13.1 k), single fixed-sequence task, no GroupConstraint.
        var competition = CompetitionAdopting(SeedNzNAles123.Definition, 6);

        var result = competition.DrawPhase(4, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.roundsInvalid");
    }

    [Fact]
    public void DrawPhase_real_corpus_F3B_emits_each_round_as_three_task_rounds_in_definition_order()
    {
        // F3B: TasksPerRound = 3 (a round is one flight each of A, B and C),
        // minima A=5, B=3, C=8 — 12 pilots give 2, 4 and 1 groups per task-round.
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(2, [], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Rounds.Select(r => r.Ordinal).Should().Equal(1, 2);
        foreach (var round in result.Value.Rounds)
        {
            round.TaskRounds.Select(tr => tr.Ordinal).Should().Equal(1, 2, 3);
            round.TaskRounds.Select(tr => tr.TaskRef).Should().Equal("A", "B", "C");
            round.TaskRounds.Should().OnlyContain(tr => tr.State == TaskRoundState.Drawn);
            round.TaskRounds.Select(tr => tr.Groups.Length).Should().Equal(2, 4, 1);

            foreach (var taskRound in round.TaskRounds)
            {
                var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToArray();
                placed.Length.Should().Be(12);
                placed.Distinct().Count().Should().Be(12);
                taskRound.Groups.Select(g => g.Ordinal).Should().Equal(Enumerable.Range(1, taskRound.Groups.Length));
            }

            round.TaskRounds[0].Groups.Select(g => g.CompetitorRefs.Length).Should().Equal(6, 6);
            round.TaskRounds[1].Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 3);
            round.TaskRounds[2].Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 12);
        }

        var groupIds = result.Value.Rounds.SelectMany(r => r.TaskRounds).SelectMany(tr => tr.Groups).Select(g => g.Id).ToArray();
        groupIds.Distinct().Count().Should().Be(groupIds.Length);
    }

    [Fact]
    public void DrawPhase_real_corpus_F3B_task_rounds_group_the_same_pilots_identically_on_every_draw()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        static CompetitorId[][] Membership(PhaseDrawn drawn) =>
            [.. drawn.Rounds
                .SelectMany(r => r.TaskRounds)
                .SelectMany(tr => tr.Groups)
                .Select(g => g.CompetitorRefs.ToArray())];

        var first = competition.DrawPhase(3, [], DateTimeOffset.UtcNow);
        var second = competition.DrawPhase(3, [], DateTimeOffset.UtcNow);

        Membership(first.Value).Should().BeEquivalentTo(Membership(second.Value), o => o.WithStrictOrdering());
    }

    [Fact]
    public void DrawPhase_against_a_catalogue_choice_phase_with_no_selection_fails_with_a_stable_code()
    {
        // F3K's preliminary phase: ChooseFromCatalogue, task selection required.
        var competition = CompetitionAdopting(SeedF3K.Definition, 10);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionRequired");
    }

    [Fact]
    public void DrawPhase_with_a_task_selection_for_a_fixed_sequence_phase_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.DrawPhase(1, ["D"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionNotPermitted");
    }

    [Fact]
    public void DrawPhase_with_a_task_selection_count_not_matching_rounds_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3K.Definition, 10);

        var result = competition.DrawPhase(5, ["A", "B", "C"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionCountMismatch");
    }

    [Fact]
    public void DrawPhase_with_a_task_code_not_in_the_catalogue_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3K.Definition, 10);

        var result = competition.DrawPhase(1, ["Z"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskNotInCatalogue");
    }

    [Fact]
    public void DrawPhase_with_a_repeated_task_where_the_phase_requires_distinct_tasks_fails_with_a_stable_code()
    {
        // F3K's preliminary phase: RequireDistinctTaskPerRound (F3K.10).
        var competition = CompetitionAdopting(SeedF3K.Definition, 10);

        var result = competition.DrawPhase(5, ["A", "A", "B", "C", "D"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionNotDistinct");
    }

    [Fact]
    public void DrawPhase_real_corpus_F3K_with_5_distinct_catalogue_tasks_succeeds_with_the_named_task_per_round()
    {
        var competition = CompetitionAdopting(SeedF3K.Definition, 10); // F3K.9.1 minPerGroup 5, literal
        var selection = new[] { "A", "B", "C", "D", "E" };

        var result = competition.DrawPhase(5, [.. selection], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Rounds.Length.Should().Be(5);
        result.Value.Rounds.Select(r => r.TaskRounds[0].TaskRef).Should().Equal(selection);
        foreach (var round in result.Value.Rounds)
        {
            var placed = round.TaskRounds[0].Groups.SelectMany(g => g.CompetitorRefs).ToArray();
            placed.Length.Should().Be(10);
            placed.Distinct().Count().Should().Be(10);
        }
    }

    [Fact]
    public void DrawPhase_real_corpus_F5K_after_binding_minPerGroup_with_catalogue_tasks_succeeds()
    {
        var competition = CompetitionAdopting(SeedF5K.Definition, 10);
        var bound = competition.BindParameter("minPerGroup", MeasuredValue.Of(5m), "CD", DateTimeOffset.UtcNow);
        bound.IsSuccess.Should().BeTrue(bound.Code);
        competition = competition.Apply(bound.Value);

        var selection = new[] { "A", "B", "C" };
        var result = competition.DrawPhase(3, [.. selection], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Rounds.Select(r => r.TaskRounds[0].TaskRef).Should().Equal(selection);
    }

    [Fact]
    public void DrawPhase_real_corpus_F5K_without_binding_minPerGroup_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF5K.Definition, 10);

        var result = competition.DrawPhase(3, ["A", "B", "C"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.parameterUnbound");
    }

    [Fact]
    public void DrawPhase_against_an_empty_field_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 0);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.fieldEmpty");
    }

    [Fact]
    public void DrawPhase_with_a_field_smaller_than_minPerGroup_fails_with_a_stable_code()
    {
        // A doctored Shall minimum of 5 on F3K's Task A; 4 eligible pilots cannot fill one group.
        var definition = WithTaskGroup(SeedF3K.Definition, "A", new GroupConstraint { MinPerGroup = 5, MinEnforcement = MinEnforcement.Shall });
        var competition = CompetitionAdopting(definition, 4);

        var result = competition.DrawPhase(1, ["A"], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.fieldTooSmall");
    }

    [Fact]
    public void DrawPhase_against_an_unbound_parameterised_minPerGroup_fails_with_a_stable_code()
    {
        var definition = WithUnboundMinPerGroup(SeedF3J.Definition);
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.parameterUnbound");
    }

    [Fact]
    public void DrawPhase_excludes_withdrawn_competitors_from_every_group()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 8);
        var toWithdraw = competition.Competitors.Take(2).Select(c => c.Id).ToArray();
        foreach (var id in toWithdraw)
        {
            var withdrawn = competition.WithdrawCompetitor(id, DateTimeOffset.UtcNow);
            competition = competition.Apply(withdrawn.Value);
        }

        var result = competition.DrawPhase(2, [], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue();
        foreach (var round in result.Value.Rounds)
        {
            var placed = round.TaskRounds[0].Groups.SelectMany(g => g.CompetitorRefs).ToArray();
            placed.Length.Should().Be(6);
            placed.Should().NotContain(toWithdraw);
        }
    }

    [Fact]
    public void DrawPhase_against_a_task_with_no_GroupConstraint_puts_the_whole_field_in_one_group_every_round()
    {
        var competition = CompetitionAdopting(SeedNzNAles123.Definition, 5);

        var result = competition.DrawPhase(3, [], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue();
        foreach (var round in result.Value.Rounds)
        {
            var taskRound = round.TaskRounds[0];
            taskRound.Groups.Length.Should().Be(1);
            taskRound.Groups[0].CompetitorRefs.Length.Should().Be(5);
        }
    }

    [Fact]
    public void DrawPhase_with_targetGroupSize_on_a_task_with_no_GroupConstraint_splits_into_operational_groups_with_a_recorded_warning()
    {
        // NZ N (ALES 123) scores individually; the group split only manages flying order.
        var competition = CompetitionAdopting(SeedNzNAles123.Definition, 9);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow, targetGroupSize: 4);

        result.IsSuccess.Should().BeTrue();
        var taskRound = result.Value.Rounds[0].TaskRounds[0];
        taskRound.Groups.Length.Should().Be(2);
        taskRound.Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(4, 5);
        result.Advisories.Where(a => a.Code != "drawPhase.roundsBelowClassMinimum").Should().ContainSingle()
            .Which.Code.Should().Be("drawPhase.operationalGroups");
    }

    [Fact]
    public void DrawPhase_with_targetGroupSize_above_the_class_minimum_draws_fewer_fuller_groups()
    {
        // F3K.9.1 minimum 5: 12 pilots default to 2 groups (6, 6); asking for
        // 6 keeps that shape explicitly rather than changing it.
        var competition = CompetitionAdopting(SeedF3K.Definition, 12);

        var result = competition.DrawPhase(1, ["A"], DateTimeOffset.UtcNow, targetGroupSize: 6);

        result.IsSuccess.Should().BeTrue();
        var taskRound = result.Value.Rounds[0].TaskRounds[0];
        taskRound.Groups.Length.Should().Be(2);
        taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 6);
        result.Advisories.Where(a => a.Code != "drawPhase.roundsBelowClassMinimum").Should().BeEmpty();
    }

    [Fact]
    public void DrawPhase_with_targetGroupSize_below_a_shall_minimum_refuses()
    {
        var definition = WithTaskGroup(SeedF3K.Definition, "A", new GroupConstraint { MinPerGroup = 5, MinEnforcement = MinEnforcement.Shall });
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.DrawPhase(1, ["A"], DateTimeOffset.UtcNow, targetGroupSize: 3);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.groupBelowClassMinimum");
    }

    [Fact]
    public void DrawPhase_with_targetGroupSize_below_a_should_minimum_draws_with_a_recorded_warning()
    {
        // F3J.6.1 a) "should": the CD's smaller groups stand, warned.
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow, targetGroupSize: 4);

        result.IsSuccess.Should().BeTrue();
        var taskRound = result.Value.Rounds[0].TaskRounds[0];
        taskRound.Groups.Length.Should().Be(3);
        taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 4);
        result.Advisories.Where(a => a.Code != "drawPhase.roundsBelowClassMinimum").Should().ContainSingle()
            .Which.Code.Should().Be("drawPhase.groupBelowClassMinimum");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-3)]
    public void DrawPhase_with_targetGroupSize_below_two_fails_with_a_stable_code(int target)
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.DrawPhase(1, [], DateTimeOffset.UtcNow, targetGroupSize: target);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizeInvalid");
    }
}

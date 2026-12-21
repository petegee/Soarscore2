using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Decide tests for <see cref="Competition.BindParameter"/>, using seed classes where
/// they have the shape and a fixture only for one with both binding points.</summary>
public class BindParameterDecideTests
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
            CompetitionId.New(), "Bind Test Comp", "Nowhere",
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

    /// <summary>F3J plus a synthetic BeforeFlying parameter ("windSpeed"), so one drawable
    /// definition carries both binding points.</summary>
    private static ClassDefinition WithBeforeFlyingParameter(ClassDefinition definition) =>
        definition with
        {
            Parameters = definition.Parameters.Add(
                new Parameter { Name = "windSpeed", Kind = MeasuredKind.Number, BoundAt = ParameterBindingPoint.BeforeFlying }),
        };

    /// <summary>Real F3K drawn with tasks A-E, one per round: round 1's task references
    /// workingTime.A and round 2's does not.</summary>
    private static Competition DrawnF3K()
    {
        var competition = CompetitionAdopting(SeedF3K.Definition, 10);
        var drawn = competition.DrawPhase(5, ["A", "B", "C", "D", "E"], DateTimeOffset.UtcNow);
        drawn.IsSuccess.Should().BeTrue();
        return competition.Apply(drawn.Value);
    }

    [Fact]
    public void BindParameter_against_an_undeclared_name_fails_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var result = competition.BindParameter("notAThing", MeasuredValue.Of(5m), "CD", DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.notDeclared");
    }

    [Fact]
    public void BindParameter_with_the_wrong_MeasuredKind_fails_with_a_stable_code()
    {
        // F3J's carryPenalties is a Flag parameter (SeedF3J.cs).
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var result = competition.BindParameter("carryPenalties", MeasuredValue.Of(5m), "CD", DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.kindMismatch");
    }

    [Fact]
    public void BindParameter_with_a_value_outside_AllowedValues_fails_with_a_stable_code()
    {
        // F5K's nlh: allowed [60, 70] (SeedF5K.cs, 5.5.10.3).
        var competition = CompetitionAdopting(SeedF5K.Definition, 6);

        var result = competition.BindParameter("nlh", MeasuredValue.Of(65m), "CD", DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.valueNotAllowed");
    }

    // The CompetitionSetup freeze applies once the live draw is accepted, so a rebind between
    // reject and redraw stays possible. DrawAccepted is hand-folded.

    [Fact]
    public void BindParameter_a_CompetitionSetup_parameter_succeeds_after_the_draw_but_fails_once_accepted()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);
        var drawn = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);

        // Between draw and acceptance the rebind window is open — rebinding
        // minPerGroup may be precisely why the CD rejects.
        var beforeAccept = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(3m), "CD", DateTimeOffset.UtcNow);
        beforeAccept.IsSuccess.Should().BeTrue();
        competition = competition.Apply(beforeAccept.Value);

        competition = competition.Apply(new DrawAccepted(drawn.Value.PhaseOrdinal, DateTimeOffset.UtcNow));

        // F3J's flyoffMinRounds: CompetitionSetup, no default (SeedF3J.cs).
        var afterAccept = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(4m), "CD", DateTimeOffset.UtcNow);

        afterAccept.IsFailure.Should().BeTrue();
        afterAccept.Code.Should().Be("competition.parameter.frozen");
    }

    [Fact]
    public void BindParameter_succeeds_and_carries_the_bound_value_through()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);
        var at = DateTimeOffset.UtcNow;

        var result = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(3m), "CD Jane", at);

        result.IsSuccess.Should().BeTrue();
        result.Value.Binding.ParameterName.Should().Be("flyoffMinRounds");
        result.Value.Binding.BoundValue.Should().Be(MeasuredValue.Of(3m));
        result.Value.Binding.By.Should().Be("CD Jane");
        result.Value.Binding.At.Should().Be(at);
    }

    [Fact]
    public void BindParameter_rebinding_before_the_draw_succeeds_and_Apply_folds_both_bindings()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var first = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(3m), "CD", DateTimeOffset.UtcNow);
        first.IsSuccess.Should().BeTrue();
        competition = competition.Apply(first.Value);

        var second = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(5m), "CD", DateTimeOffset.UtcNow);
        second.IsSuccess.Should().BeTrue();
        competition = competition.Apply(second.Value);

        competition.ParameterBindings.Length.Should().Be(2);
        competition.ParameterBindings.Select(b => b.BoundValue).Should().Equal(MeasuredValue.Of(3m), MeasuredValue.Of(5m));
    }

    [Fact]
    public void BindParameter_a_BeforeFlying_parameter_binds_even_after_acceptance_while_a_CompetitionSetup_one_freezes()
    {
        // Acceptance freezes setup choices, never flying-day ones: the BeforeFlying
        // parameter still binds while the CompetitionSetup one refuses.
        var definition = WithBeforeFlyingParameter(SeedF3J.Definition);
        var competition = CompetitionAdopting(definition, 12);
        var drawn = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);
        competition = competition.Apply(new DrawAccepted(drawn.Value.PhaseOrdinal, DateTimeOffset.UtcNow));

        var beforeFlying = competition.BindParameter("windSpeed", MeasuredValue.Of(4.5m), "CD", DateTimeOffset.UtcNow);
        beforeFlying.IsSuccess.Should().BeTrue();

        var competitionSetup = competition.BindParameter("flyoffMinRounds", MeasuredValue.Of(3m), "CD", DateTimeOffset.UtcNow);
        competitionSetup.IsFailure.Should().BeTrue();
        competitionSetup.Code.Should().Be("competition.parameter.frozen");
    }

    // Round-scope tests.

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 1)]
    public void BindParameter_round_scoped_with_only_one_of_phase_or_round_given_fails_with_a_stable_code(int? phaseOrdinal, int? roundOrdinal)
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var result = competition.BindParameter(
            "flyoffMinRounds", MeasuredValue.Of(3m), "CD", DateTimeOffset.UtcNow, phaseOrdinal, roundOrdinal);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundScopeIncomplete");
    }

    [Fact]
    public void BindParameter_round_scoped_against_a_non_PerRound_parameter_fails_with_a_stable_code_even_when_no_phase_is_drawn()
    {
        // flyoffMinRounds is CompetitionSetup (SeedF3J.cs) — the BoundAt check
        // fires before the round-exists check, so no draw is needed to prove it.
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);

        var result = competition.BindParameter(
            "flyoffMinRounds", MeasuredValue.Of(3m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundScopeNotPermitted");
    }

    [Fact]
    public void BindParameter_round_scoped_against_a_round_that_was_never_drawn_fails_with_a_stable_code()
    {
        var competition = DrawnF3K();

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 99);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundNotFound");
    }

    [Fact]
    public void BindParameter_round_scoped_against_a_round_whose_task_does_not_consume_the_parameter_fails_with_a_stable_code()
    {
        // Round 2's task is B (F3K.11.2), which references workingTime.B, not workingTime.A.
        var competition = DrawnF3K();

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 2);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.notConsumedByTask");
        result.Message.Should().Contain("task (").And.Contain("does not consume 'workingTime.A'");
    }

    [Fact]
    public void BindParameter_round_scoped_against_a_round_that_has_left_Drawn_fails_with_a_stable_code()
    {
        var competition = DrawnF3K();
        competition = competition.Apply(new TaskRoundCompleted(
            PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1, DateTimeOffset.UtcNow));

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundFrozen");
    }

    [Fact]
    public void BindParameter_round_scoped_against_a_still_Drawn_round_that_has_flights_open_fails_with_a_stable_code()
    {
        // A rebind after flying starts but before the round completes is refused. roundHasEntries comes
        // from the handler; the code differs from roundFrozen because a CD can act on the difference.
        var competition = DrawnF3K();

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow,
            phaseOrdinal: 0, roundOrdinal: 1, roundHasEntries: true);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundInProgress");
    }

    /// <summary>Real F3B (task-rounds A/B/C) with three synthetic PerRound parameters: A and C
    /// each use their own workingTime; workingTime.Z is used by no task.</summary>
    private static Competition DrawnF3BWithRoundScopedParameters()
    {
        var definition = SeedF3B.Definition;
        var phase = definition.Phases[0];
        var definitionWithParameters = definition with
        {
            Parameters = definition.Parameters
                .Add(new Parameter { Name = "workingTime.A", Kind = MeasuredKind.Number, BoundAt = ParameterBindingPoint.PerRound })
                .Add(new Parameter { Name = "workingTime.C", Kind = MeasuredKind.Number, BoundAt = ParameterBindingPoint.PerRound })
                .Add(new Parameter { Name = "workingTime.Z", Kind = MeasuredKind.Number, BoundAt = ParameterBindingPoint.PerRound }),
            Phases = definition.Phases.SetItem(0, phase with
            {
                Tasks = [.. phase.Tasks.Select(t => t.Code is "A" or "C"
                    ? t with { Timing = t.Timing with { WorkingTime = NumberOrParam.Param($"workingTime.{t.Code}") } }
                    : t)],
            }),
        };

        var competition = CompetitionAdopting(definitionWithParameters, 12);
        var drawn = competition.DrawPhase(1, [], DateTimeOffset.UtcNow);
        drawn.IsSuccess.Should().BeTrue();
        return competition.Apply(drawn.Value);
    }

    [Fact]
    public void BindParameter_unscoped_on_a_multi_task_round_is_unaffected_by_the_round_shape()
    {
        var competition = DrawnF3BWithRoundScopedParameters();

        var result = competition.BindParameter("workingTime.Z", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void BindParameter_round_scoped_on_a_multi_task_round_succeeds_when_a_later_task_consumes_the_parameter()
    {
        // Round 1 is A, B, C; only C (the last task-round) references workingTime.C.
        var competition = DrawnF3BWithRoundScopedParameters();

        var result = competition.BindParameter(
            "workingTime.C", MeasuredValue.Of(240m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);

        result.IsSuccess.Should().BeTrue();
        result.Value.Binding.RoundOrdinal.Should().Be(1);
    }

    [Fact]
    public void BindParameter_round_scoped_on_a_multi_task_round_against_a_parameter_no_task_consumes_fails_with_a_stable_code()
    {
        var competition = DrawnF3BWithRoundScopedParameters();

        var result = competition.BindParameter(
            "workingTime.Z", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.notConsumedByTask");
    }

    [Fact]
    public void BindParameter_round_scoped_on_a_multi_task_round_is_frozen_when_any_one_task_round_has_left_Drawn()
    {
        // Task-round B completes; A and C are still Drawn. The freeze is the
        // round's, not the task-round's, so both A's and C's parameters refuse.
        var competition = DrawnF3BWithRoundScopedParameters();
        competition = competition.Apply(new TaskRoundCompleted(
            PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 2, DateTimeOffset.UtcNow));

        var consumedByA = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);
        var consumedByC = competition.BindParameter(
            "workingTime.C", MeasuredValue.Of(240m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);

        consumedByA.IsFailure.Should().BeTrue();
        consumedByA.Code.Should().Be("competition.parameter.roundFrozen");
        consumedByC.IsFailure.Should().BeTrue();
        consumedByC.Code.Should().Be("competition.parameter.roundFrozen");
    }

    [Fact]
    public void BindParameter_unscoped_is_unaffected_by_a_round_having_flights_open()
    {
        // The unscoped path never asks the question — and the handler never
        // runs the query that answers it.
        var competition = DrawnF3K();

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow, roundHasEntries: true);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void BindParameter_round_scoped_against_the_round_whose_task_consumes_it_succeeds_and_carries_the_scope_through()
    {
        // Round 1's task is A (F3K.11.1), which references workingTime.A.
        var competition = DrawnF3K();
        var at = DateTimeOffset.UtcNow;

        var result = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(420m), "CD Jane", at, phaseOrdinal: 0, roundOrdinal: 1);

        result.IsSuccess.Should().BeTrue();
        result.Value.Binding.ParameterName.Should().Be("workingTime.A");
        result.Value.Binding.BoundValue.Should().Be(MeasuredValue.Of(420m));
        result.Value.Binding.PhaseOrdinal.Should().Be(0);
        result.Value.Binding.RoundOrdinal.Should().Be(1);
    }

    [Fact]
    public void A_round_scoped_binding_wins_for_its_own_round_and_the_unscoped_binding_still_governs_elsewhere()
    {
        // Round 1 flies task A and round 5 task E. Binding workingTime.A to round 1 must win
        // there and have no effect on E's own PerRound parameter at round 5.
        var competition = DrawnF3K();

        var unscoped = competition.BindParameter("workingTime.A", MeasuredValue.Of(420m), "CD", DateTimeOffset.UtcNow);
        unscoped.IsSuccess.Should().BeTrue();
        competition = competition.Apply(unscoped.Value);

        var roundScoped = competition.BindParameter(
            "workingTime.A", MeasuredValue.Of(600m), "CD", DateTimeOffset.UtcNow, phaseOrdinal: 0, roundOrdinal: 1);
        roundScoped.IsSuccess.Should().BeTrue();
        competition = competition.Apply(roundScoped.Value);

        var atRound1 = ScoringService.FlattenParameterBindings(competition.ParameterBindings, phaseOrdinal: 0, roundOrdinal: 1);
        atRound1["workingTime.A"].Number.Should().Be(600m);

        // workingTime.E is unbound, so round 5 falls through to the declared default (600).
        var atRound5 = ScoringService.FlattenParameterBindings(competition.ParameterBindings, phaseOrdinal: 0, roundOrdinal: 5);
        atRound5.Should().NotContainKey("workingTime.E");
    }
}

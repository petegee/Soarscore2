using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The <see cref="Competition.Finalise"/> validity gate on real seed shapes: F3J.3.1 a
/// MinRounds, F3B.2.1 b MinTasks, F5K's CD-decided minRounds (5.5.10 states no rule).</summary>
public class FinaliseDecideTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 3, 14, 10, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<DeclaredResult> OneResult =
    [
        new() { CompetitorRef = CompetitorId.New(), Aggregate = 1000m, Placing = 1, Promoted = false },
    ];

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = At,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Finalise Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, At);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), At);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    /// <summary>F3J, 12 competitors, <paramref name="rounds"/> drawn, the first <paramref name="complete"/> of them completed.</summary>
    private static Competition DrawnF3J(int rounds, int complete)
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);
        var drawn = competition.DrawPhase(rounds, [], At);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);

        foreach (var round in Enumerable.Range(1, complete - 1 + 1))
        {
            competition = competition.Apply(new TaskRoundCompleted(0, round, 1, At));
        }

        return competition;
    }

    /// <summary>One round with a Complete task-round per named task, applied as a PhaseDrawn
    /// since F3B and F5K cannot be drawn. Groups are empty: Finalise reads state and TaskRef.</summary>
    private static Competition WithOneFlownRound(Competition competition, params string[] taskCodes)
    {
        var taskRounds = taskCodes
            .Select((code, i) => new TaskRound
            {
                Ordinal = i + 1,
                State = TaskRoundState.Complete,
                TaskRef = code,
                Groups = [new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [] }],
            })
            .ToImmutableArray();

        var round = new Round { Ordinal = 1, TaskRounds = taskRounds };
        var draw = new Draw { CreatedAt = At, Status = "drawn" };
        return competition.Apply(new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], At));
    }

    /// <summary>F3B with MinTasks raised to 3: its real 1 can never fail, since any
    /// counted round already contributes a distinct task.</summary>
    private static ClassDefinition WithMinTasks(ClassDefinition definition, int minTasks)
    {
        var phase = definition.Phases[0];
        return definition with
        {
            Phases = definition.Phases.SetItem(0, phase with { Validity = phase.Validity with { MinTasks = minTasks } }),
        };
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Finalise_with_a_blank_By_fails_with_a_stable_code(string by)
    {
        var competition = DrawnF3J(rounds: 4, complete: 4);

        var result = competition.Finalise(OneResult, [], by, At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.byRequired");
    }

    [Fact]
    public void Finalise_with_no_declared_results_fails_with_a_stable_code()
    {
        // Finalisation.DeclaredResults is 1..*.
        var competition = DrawnF3J(rounds: 4, complete: 4);

        var result = competition.Finalise([], [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.noResults");
    }

    [Fact]
    public void Finalise_against_an_already_finalised_competition_with_no_new_outcomes_fails_with_a_stable_code()
    {
        var competition = DrawnF3J(rounds: 4, complete: 4);
        var first = competition.Finalise(OneResult, [], "CD Jane", At);
        first.IsSuccess.Should().BeTrue();
        competition = competition.Apply(first.Value);

        // Re-finalisation with no new tie-break outcomes should still fail
        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.alreadyFinalised");
    }

    [Fact]
    public void Finalise_against_an_already_finalised_competition_with_new_tie_break_outcomes_succeeds()
    {
        // After a tie-break outcome is recorded, a new finalisation appends updated results.
        var (competition, competitors) = BuildDrawnF5KForTieBreak();

        var first = competition.Finalise(OneResult, [], "CD Jane", At);
        if (first.IsFailure)
        {
            throw new InvalidOperationException($"First Finalise failed: {first.Code} - {first.Message}");
        }
        first.IsSuccess.Should().BeTrue();
        competition = competition.Apply(first.Value);

        // Record a tie-break outcome after finalisation (using a later timestamp)
        var tieBreakDirective = new TieBreakFlyoff();
        var outcomeResult = competition.RecordTieBreakOutcome(
            new TieBreakOutcome
            {
                PhaseOrdinal = 0,
                Directive = tieBreakDirective,
                Placings =
                [
                    new TieBreakOutcomePlacing(competitors[0], 1),
                    new TieBreakOutcomePlacing(competitors[1], 2),
                ],
                Reason = "Post-finalisation ruling",
                By = "CD Jane",
                At = Later,
            });
        outcomeResult.IsSuccess.Should().BeTrue();
        competition = competition.Apply(outcomeResult.Value);

        // Re-finalisation should now succeed
        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
        competition = competition.Apply(result.Value);
        competition.Finalisations.Should().HaveCount(2);
    }

    [Fact]
    public void Re_finalisation_needs_a_tie_break_outcome_recorded_after_the_latest_finalisation_not_the_first()
    {
        // Finalised at 9:00 and again at 11:00; the outcome logged at 10:00 predates the latest one.
        var (competition, competitors) = BuildDrawnF5KForTieBreak();
        competition = competition.Apply(competition.Finalise(OneResult, [], "CD Jane", At).Value);
        var outcome = competition.RecordTieBreakOutcome(
            new TieBreakOutcome
            {
                PhaseOrdinal = 0,
                Directive = new TieBreakFlyoff(),
                Placings = [new TieBreakOutcomePlacing(competitors[0], 1), new TieBreakOutcomePlacing(competitors[1], 2)],
                Reason = "Flyoff",
                By = "CD Jane",
                At = Later,
            });
        competition = competition.Apply(outcome.Value);
        var second = competition.Finalise(OneResult, [], "CD Jane", Later.AddHours(1));
        second.IsSuccess.Should().BeTrue(second.Code);
        competition = competition.Apply(second.Value);

        var third = competition.Finalise(OneResult, [], "CD Jane", Later.AddHours(2));

        third.Code.Should().Be("finalise.alreadyFinalised");
    }

    [Fact]
    public void A_phase_scope_finalisation_does_not_count_toward_the_competition_revision()
    {
        var competition = DrawnF3J(rounds: 4, complete: 4);
        competition = competition.Apply(new Finalised(new Finalisation
        {
            Scope = FinalisationScope.Phase,
            Revision = 1,
            By = "CD Jane",
            At = At,
            DeclaredResults = OneResult,
        }));

        var result = competition.Finalise(OneResult, [], "CD Jane", Later);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Finalisation.Revision.Should().Be(1);
    }

    /// <summary>F5K, 2 competitors, 1 phase drawn, round complete — minimal setup for tie-break test. minRounds parameter bound to 1.</summary>
    private static (Competition Competition, ImmutableArray<CompetitorId> Competitors) BuildDrawnF5KForTieBreak()
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = SeedF5K.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF5K.Definition.Version,
            AdoptedAt = At,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Tie-Break Finalise Test Comp", "Nowhere",
            new DateOnly(2026, 9, 7), new DateOnly(2026, 9, 8),
            "1.0.0", adoptedRules, At);

        var competition = Competition.Create(created);

        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), At);
            competition = competition.Apply(registered.Value);
            competitors.Add(registered.Value.Competitor.Id);
        }

        // Bind minRounds parameter to 1 (F5K has no rulebook minimum)
        var bound = competition.BindParameter("minRounds", MeasuredValue.Of(1m), "CD Jane", At);
        bound.IsSuccess.Should().BeTrue();
        competition = competition.Apply(bound.Value);

        // Hand-build a drawn phase with one group (simulating a tie-break group)
        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitors[0]] };
        var taskCode = SeedF5K.Definition.Phases[0].Tasks[0].Code;
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = taskCode, Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        var draw = new Draw { CreatedAt = At, Status = "drawn" };
        competition = competition.Apply(new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], At));
        competition = competition.Apply(new TaskRoundCompleted(0, 1, 1, At));

        return (competition, competitors.ToImmutable());
    }

    [Fact]
    public void Finalise_when_MinRounds_is_an_unbound_parameter_fails_with_a_stable_code()
    {
        // F5K: 5.5.10 defines no minimum-rounds rule, so minRounds is a
        // CD-bound parameter with no declared default (SeedF5K.cs).
        var competition = CompetitionAdopting(SeedF5K.Definition, 10);
        competition = WithOneFlownRound(competition, "A");

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.parameterUnbound");
    }

    [Fact]
    public void Finalise_with_MinRounds_bound_after_being_unbound_passes_the_same_gate()
    {
        // The CD's binding is all that makes it finalisable. minRounds is a
        // CompetitionSetup parameter, so it is bound before the phase is applied.
        var competition = CompetitionAdopting(SeedF5K.Definition, 10);
        var bound = competition.BindParameter("minRounds", MeasuredValue.Of(1m), "CD Jane", At);
        bound.IsSuccess.Should().BeTrue();
        competition = competition.Apply(bound.Value);
        competition = WithOneFlownRound(competition, "A");

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Finalise_with_fewer_complete_rounds_than_the_class_requires_fails_with_a_stable_code()
    {
        // F3J.3.1 a: MinRounds = 4.
        var competition = DrawnF3J(rounds: 4, complete: 3);

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.notEnoughRounds");
    }

    [Fact]
    public void Finalise_does_not_count_an_annulled_round_toward_validity()
    {
        // Fully flown, not merely complete-or-annulled: nothing is left to fly, yet it is invalid.
        var competition = DrawnF3J(rounds: 4, complete: 3);
        competition = competition.Apply(new TaskRoundAnnulled(0, 4, 1, "Winch failure", At));

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.notEnoughRounds");
    }

    [Fact]
    public void Finalise_of_an_undrawn_competition_fails_with_notEnoughRounds()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        // The gate loops over Phases, so with none it never runs: an undrawn competition
        // needs its own check to fail as notEnoughRounds.
        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.notEnoughRounds");
    }

    [Fact]
    public void Finalise_with_fewer_distinct_complete_tasks_than_MinTasks_fails_with_a_stable_code()
    {
        // F3B.2.1 b: MinTasks, raised to 3 so it can fail. The default minRounds of 1
        // is met by the single flown round, so the tasks gate is reached.
        var competition = CompetitionAdopting(WithMinTasks(SeedF3B.Definition, 3), 12);
        competition = WithOneFlownRound(competition, "A");

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.notEnoughTasks");
    }

    [Fact]
    public void Finalise_counts_distinct_tasks_across_the_complete_rounds_and_passes_MinTasks_when_they_are_all_flown()
    {
        // The real F3B round: one flight each of A, B and C (F3B.2.1).
        var competition = CompetitionAdopting(WithMinTasks(SeedF3B.Definition, 3), 12);
        competition = WithOneFlownRound(competition, "A", "B", "C");

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Finalise_resolves_MinRounds_from_a_binding_rather_than_the_declared_default()
    {
        // F3B's minRounds: default 1, allowed [1, 5] — 5 at World/Continental
        // Championships (F3B.2.1 b). Bound to 5, one flown round is not enough.
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var bound = competition.BindParameter("minRounds", MeasuredValue.Of(5m), "CD Jane", At);
        bound.IsSuccess.Should().BeTrue();
        competition = competition.Apply(bound.Value);
        competition = WithOneFlownRound(competition, "A");

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.notEnoughRounds");
    }

    [Fact]
    public void Finalise_succeeds_at_revision_one_and_carries_the_declared_results_through()
    {
        var competition = DrawnF3J(rounds: 4, complete: 4);
        var declared = ImmutableArray.Create(
            new DeclaredResult { CompetitorRef = competition.Competitors[0].Id, Aggregate = 1000m, Placing = 1, Promoted = false },
            new DeclaredResult { CompetitorRef = competition.Competitors[1].Id, Aggregate = 987.5m, Placing = 2, Promoted = false });

        var result = competition.Finalise(declared, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
        var finalisation = result.Value.Finalisation;
        finalisation.Scope.Should().Be(FinalisationScope.Competition);
        finalisation.Revision.Should().Be(1);
        finalisation.By.Should().Be("CD Jane");
        finalisation.At.Should().Be(At);
        finalisation.DeclaredResults.Should().Equal(declared);

        // Promotion is competition-scope finalisation's non-question: there is
        // no next phase to be promoted into (decision 2 in the plan).
        finalisation.DeclaredResults.Should().OnlyContain(r => !r.Promoted);

        competition = competition.Apply(result.Value);
        competition.Finalisations.Should().ContainSingle();
    }

    [Fact]
    public void Finalise_is_not_blocked_by_more_rounds_being_drawn_than_the_class_minimum()
    {
        // MinRounds is a floor, never a target: 5 drawn, 4 complete, F3J's 4 met.
        var competition = DrawnF3J(rounds: 5, complete: 4);

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
    }

    // ---------------------------------------------- team results
    /// <summary>One declared team standing, shaped as FinaliseCompetitionHandler maps one.</summary>
    private static ImmutableArray<DeclaredTeamResult> OneTeamResult =>
    [
        new()
        {
            TeamRef = ScoringTeamId.New(),
            Name = "Eagles",
            Total = 1500m,
            Placing = 1,
            Contributors =
            [
                new DeclaredTeamContributor { CompetitorRef = CompetitorId.New(), Score = 600m, Placing = 1 },
                new DeclaredTeamContributor { CompetitorRef = CompetitorId.New(), Score = 500m, Placing = 2 },
            ],
            PlacingSum = 3,
            BestIndividualPlacing = 1,
        },
    ];

    private static Competition WithTeamClassification(Competition competition, bool enabled)
    {
        var configured = Competition.ConfigureTeamClassification(enabled, "CD Jane", At);
        configured.IsSuccess.Should().BeTrue(configured.Code ?? "classification configured");
        return competition.Apply(configured.Value);
    }

    private static Competition WithScoringTeam(Competition competition)
    {
        var defined = competition.DefineScoringTeam(ScoringTeamId.New(), "Eagles", At);
        defined.IsSuccess.Should().BeTrue(defined.Code ?? "scoring team defined");
        return competition.Apply(defined.Value);
    }

    [Fact]
    public void Finalise_with_team_results_while_classification_is_absent_fails_with_teamResultsNotPermitted()
    {
        // Never configured: the classification has never been switched on, so
        // there is nothing for a declared team result to answer to.
        var competition = DrawnF3J(rounds: 4, complete: 4);

        var result = competition.Finalise(OneResult, OneTeamResult, "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.teamResultsNotPermitted");
    }

    [Fact]
    public void Finalise_with_team_results_while_classification_is_disabled_fails_with_teamResultsNotPermitted()
    {
        // Explicitly disabled: same refusal, a different way of getting there —
        // both halves of "disabled/absent" are the same state to the decide.
        var competition = WithTeamClassification(DrawnF3J(rounds: 4, complete: 4), enabled: false);

        var result = competition.Finalise(OneResult, OneTeamResult, "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.teamResultsNotPermitted");
    }

    [Fact]
    public void Finalise_with_classification_enabled_and_teams_defined_but_no_team_results_fails_with_teamResultsMissing()
    {
        // The handler derives every defined team's standing, so an empty declaration
        // with teams classified is caller error, not a silent omission.
        var competition = WithScoringTeam(WithTeamClassification(DrawnF3J(rounds: 4, complete: 4), enabled: true));

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("finalise.teamResultsMissing");
    }

    [Fact]
    public void Finalise_with_classification_enabled_but_no_teams_defined_permits_empty_team_results()
    {
        // No teams defined means nothing to declare: a state, not an error.
        var competition = WithTeamClassification(DrawnF3J(rounds: 4, complete: 4), enabled: true);

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
        result.Value.Finalisation.DeclaredTeamResults.Should().BeEmpty();
    }

    [Fact]
    public void Finalise_with_classification_disabled_permits_empty_team_results()
    {
        var competition = WithTeamClassification(DrawnF3J(rounds: 4, complete: 4), enabled: false);

        var result = competition.Finalise(OneResult, [], "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
        result.Value.Finalisation.DeclaredTeamResults.Should().BeEmpty();
    }

    [Fact]
    public void Finalise_carries_the_declared_team_results_through_to_the_finalisation()
    {
        var competition = WithScoringTeam(WithTeamClassification(DrawnF3J(rounds: 4, complete: 4), enabled: true));

        // Hoisted once: OneTeamResult mints fresh ids per access, and the
        // comparison below is against the very instances that were declared.
        var teamResults = OneTeamResult;

        var result = competition.Finalise(OneResult, teamResults, "CD Jane", At);

        result.IsSuccess.Should().BeTrue();
        var finalisation = result.Value.Finalisation;

        // Field by field: the nested ImmutableArray makes record equality reference-based.
        finalisation.DeclaredTeamResults.Should().HaveCount(1);
        var declaredTeam = finalisation.DeclaredTeamResults[0];
        declaredTeam.TeamRef.Should().Be(teamResults[0].TeamRef);
        declaredTeam.Name.Should().Be("Eagles");
        declaredTeam.Total.Should().Be(1500m);
        declaredTeam.Placing.Should().Be(1);
        declaredTeam.PlacingSum.Should().Be(3);
        declaredTeam.BestIndividualPlacing.Should().Be(1);
        declaredTeam.Contributors.Should().Equal(teamResults[0].Contributors);

        competition = competition.Apply(result.Value);
        competition.Finalisations.Should().ContainSingle();
    }

    [Fact]
    public void Phase_scope_finalisations_carry_no_team_results()
    {
        // Phase-scope finalisation names who was promoted and carries no team results:
        // its default is an empty array.
        var phaseScope = new Finalisation
        {
            Scope = FinalisationScope.Phase,
            Revision = 1,
            By = "CD Jane",
            At = At,
            DeclaredResults = OneResult,
        };

        phaseScope.DeclaredTeamResults.Should().BeEmpty();
    }
}

// Finalising below a class minimum is an organiser's recorded ruling: a non-blank reason overrides
// MinRounds / MinTasks once at least one round has flown, and the record names what was unmet.
// Generators cover: rounds only unmet, tasks only unmet, both unmet, nothing unmet, nothing flown,
// annulled and undrawn rounds, and blank / whitespace / absent reasons. Synthetic class.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

public class FinaliseBelowMinimumPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private enum RoundOutcome { Drawn, Complete, Annulled }

    private sealed record Case(
        int Rounds, string[] TaskRefs, RoundOutcome[] Outcomes, int MinRounds, int? MinTasks, string? Reason)
    {
        public ImmutableArray<int> FlownRounds => [.. Enumerable.Range(0, Rounds).Where(i => Outcomes[i] == RoundOutcome.Complete)];

        public int DistinctTasks => FlownRounds.Select(i => TaskRefs[i]).Distinct().Count();

        public bool RoundsUnmet => FlownRounds.Length < MinRounds;

        public bool TasksUnmet => MinTasks is { } minTasks && DistinctTasks < minTasks;

        public bool AnyUnmet => RoundsUnmet || TasksUnmet;

        public bool HasReason => !string.IsNullOrWhiteSpace(Reason);
    }

    private static readonly Gen<string?> Reasons =
        Gen.OneOf<string?>(null, "", "   ", "Rain stopped play after round 3");

    private static readonly Gen<Case> Cases =
        from rounds in Gen.Int[1, 6]
        from taskRefs in Gen.OneOf("A", "B").Array[rounds]
        from outcomes in Gen.OneOf(RoundOutcome.Drawn, RoundOutcome.Complete, RoundOutcome.Annulled).Array[rounds]
        from minRounds in Gen.Int[1, 6]
        from minTasks in Gen.OneOf<int?>(null, 1, 2)
        from reason in Reasons
        select new Case(rounds, taskRefs, outcomes, minRounds, minTasks, reason);

    private static Competition Flown(Case c)
    {
        var competition = FinaliseValidityPropertyTests.BuildDrawnCompetition(c.Rounds, [.. c.TaskRefs], c.MinRounds, c.MinTasks);
        return Enumerable.Range(0, c.Rounds).Aggregate(competition, (comp, i) => c.Outcomes[i] switch
        {
            RoundOutcome.Complete => comp.Apply(new TaskRoundCompleted(0, i + 1, 1, Now)),
            RoundOutcome.Annulled => comp.Apply(new TaskRoundAnnulled(0, i + 1, 1, "test", Now)),
            _ => comp,
        });
    }

    private static ImmutableArray<DeclaredResult> Declared() => [FinaliseValidityPropertyTests.SampleDeclaredResult()];

    private static string Classification(Case c) =>
        (c.FlownRounds.IsEmpty, c.RoundsUnmet, c.TasksUnmet) switch
        {
            (true, _, _) => "nothing flown",
            (_, true, true) => "both unmet",
            (_, true, false) => "rounds unmet",
            (_, false, true) => "tasks unmet",
            _ => "all met",
        };

    [Fact]
    public void The_generator_reaches_every_class_of_case()
    {
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        Cases.Sample(c => seen[Classification(c)] = true);

        seen.Keys.Should().BeEquivalentTo("nothing flown", "both unmet", "rounds unmet", "tasks unmet", "all met");
    }

    // Passes against today's code: the refusal without a reason is unchanged behaviour.
    [Fact]
    public void Below_a_minimum_without_a_non_blank_reason_Finalise_fails_with_the_same_code_and_message_as_without_the_parameter()
    {
        Cases.Where(c => c.AnyUnmet && !c.HasReason).Sample(c =>
        {
            var competition = Flown(c);
            var baseline = competition.Finalise(Declared(), [], "CD", Now);
            var result = competition.Finalise(Declared(), [], "CD", Now, c.Reason);

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be(c.RoundsUnmet ? "finalise.notEnoughRounds" : "finalise.notEnoughTasks");
            result.Code.Should().Be(baseline.Code);
            result.Message.Should().Be(baseline.Message);
        });
    }

    [Fact]
    public void With_a_non_blank_reason_and_a_round_flown_Finalise_succeeds_declaring_exactly_the_results_it_was_given()
    {
        Cases.Where(c => c.AnyUnmet && c.HasReason && !c.FlownRounds.IsEmpty).Sample(c =>
        {
            var declared = Declared();
            var result = Flown(c).Finalise(declared, [], "CD", Now, c.Reason);

            result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            result.Value.Finalisation.DeclaredResults.Should().Equal(declared);
            result.Value.Finalisation.Scope.Should().Be(FinalisationScope.Competition);
        });
    }

    [Fact]
    public void The_unmet_list_names_exactly_the_missed_minima_with_required_and_achieved_values_even_when_both_are_missed()
    {
        Cases.Where(c => c.AnyUnmet && c.HasReason && !c.FlownRounds.IsEmpty).Sample(c =>
        {
            var result = Flown(c).Finalise(Declared(), [], "CD", Now, c.Reason);
            result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            var unmet = result.Value.Finalisation.UnmetMinima;

            ImmutableArray<UnmetMinimum> expected =
            [
                .. c.RoundsUnmet
                    ? [new UnmetMinimum { PhaseOrdinal = 0, Minimum = ValidityMinimum.MinRounds, Required = c.MinRounds, Achieved = c.FlownRounds.Length }]
                    : Array.Empty<UnmetMinimum>(),
                .. c.TasksUnmet
                    ? [new UnmetMinimum { PhaseOrdinal = 0, Minimum = ValidityMinimum.MinTasks, Required = c.MinTasks!.Value, Achieved = c.DistinctTasks }]
                    : Array.Empty<UnmetMinimum>(),
            ];
            unmet.Should().BeEquivalentTo(expected);
        });
    }

    [Fact]
    public void A_Finalisation_has_unmet_minima_and_a_reason_exactly_when_a_minimum_was_unmet_at_declaration()
    {
        // Succeeding finalisations only: below-minimum with a reason, and met with a blank or absent one.
        Cases.Where(c => (c.AnyUnmet && c.HasReason && !c.FlownRounds.IsEmpty) || (!c.AnyUnmet && !c.HasReason)).Sample(c =>
        {
            var result = Flown(c).Finalise(Declared(), [], "CD", Now, c.Reason);

            result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            var finalisation = result.Value.Finalisation;
            finalisation.UnmetMinima.IsEmpty.Should().Be(!c.AnyUnmet);
            (finalisation.BelowMinimumReason is not null).Should().Be(c.AnyUnmet);
            if (c.AnyUnmet)
            {
                finalisation.BelowMinimumReason.Should().Be(c.Reason);
            }
        });
    }

    [Fact]
    public void A_non_blank_reason_when_every_minimum_is_met_is_refused_and_a_blank_one_finalises_normally()
    {
        Cases.Where(c => !c.AnyUnmet).Sample(c =>
        {
            var result = Flown(c).Finalise(Declared(), [], "CD", Now, c.Reason);

            if (c.HasReason)
            {
                result.IsFailure.Should().BeTrue();
                result.Code.Should().Be("finalise.reasonNotNeeded");
            }
            else
            {
                result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            }
        });
    }

    // Passes against today's code: nothing flown stays refused whatever the reason.
    [Fact]
    public void Zero_rounds_flown_is_refused_with_notEnoughRounds_even_with_a_reason()
    {
        Cases.Where(c => c.FlownRounds.IsEmpty).Sample(c =>
        {
            var result = Flown(c).Finalise(Declared(), [], "CD", Now, "Rain before round 1 closed");

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be("finalise.notEnoughRounds");
        });
    }

    [Fact]
    public void Re_finalising_below_minimum_without_a_reason_is_refused_even_if_the_previous_revision_had_one()
    {
        // MinRounds is always one more than the rounds flown, so the second declaration is below minimum too.
        (from rounds in Gen.Int[2, 6]
         from flown in Gen.Int[1, rounds - 1]
         from retry in Gen.OneOf<string?>(null, "  ")
         select (rounds, flown, retry))
        .Sample(t =>
        {
            var drawn = FinaliseValidityPropertyTests.BuildDrawnCompetition(
                t.rounds, [.. Enumerable.Repeat("A", t.rounds)], minRounds: t.flown + 1, minTasks: null);
            var competition = Enumerable.Range(1, t.flown)
                .Aggregate(drawn, (c, r) => c.Apply(new TaskRoundCompleted(0, r, 1, Now)));

            var first = competition.Finalise(Declared(), [], "CD", Now, "Rain stopped play");
            first.IsSuccess.Should().BeTrue($"{first.Code}: {first.Message}");
            var finalised = competition.Apply(first.Value);

            // A tie-break outcome recorded after the finalisation is what permits a re-finalisation.
            var later = Now.AddHours(1);
            var withOutcome = finalised.Apply(new TieBreakOutcomeRecorded(new TieBreakOutcome
            {
                PhaseOrdinal = 0,
                Directive = new UndefinedRequiresRuling(),
                Placings = [],
                Reason = "ruling",
                At = later,
            }));

            var refused = withOutcome.Finalise(Declared(), [], "CD", later.AddMinutes(1), t.retry);
            refused.IsFailure.Should().BeTrue();
            refused.Code.Should().Be("finalise.notEnoughRounds");

            var restated = withOutcome.Finalise(Declared(), [], "CD", later.AddMinutes(1), "Still below the minimum");
            restated.IsSuccess.Should().BeTrue($"{restated.Code}: {restated.Message}");
            restated.Value.Finalisation.Revision.Should().Be(2);
            restated.Value.Finalisation.BelowMinimumReason.Should().Be("Still below the minimum");
        });
    }
}

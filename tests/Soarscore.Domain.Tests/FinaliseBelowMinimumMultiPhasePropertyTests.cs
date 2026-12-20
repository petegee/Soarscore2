// Below-minimum finalisation across two phases: phase 0 meets its minimum, phase 1 (drawn) does not.
// The unmet list names the phase by position, and rounds flown count across the whole competition.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

public class FinaliseBelowMinimumMultiPhasePropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private sealed record Case(int Phase0Rounds, int Phase1Rounds, int Phase1Min, int Phase1Flown);

    // Phase 1 flies fewer rounds than its minimum, including none at all; it is drawn with up to Min rounds.
    private static readonly Gen<Case> Cases =
        from phase0Rounds in Gen.Int[1, 4]
        from phase1Min in Gen.Int[1, 4]
        from phase1Rounds in Gen.Int[1, 4]
        from phase1Flown in Gen.Int[0, Math.Min(phase1Rounds, phase1Min - 1)]
        select new Case(phase0Rounds, phase1Rounds, phase1Min, phase1Flown);

    private static ClassDefinition TwoPhaseDefinition(int phase0Min, int phase1Min)
    {
        var single = FinaliseValidityPropertyTests.MakeClassDefinition(phase0Min, null);
        var first = single.Phases[0];
        return single with
        {
            Phases =
            [
                first,
                first with { Ordinal = 2, Validity = new ValidityRule { MinRounds = phase1Min } },
            ],
        };
    }

    private static Competition Build(Case c)
    {
        var definition = TwoPhaseDefinition(c.Phase0Rounds, c.Phase1Min);
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Two Phase Comp", "Nowhere", new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-two-phase", SourceVersion = definition.Version, AdoptedAt = Now },
            Now));
        competition = Enumerable.Range(0, 2).Aggregate(
            competition,
            (comp, _) => comp.Apply(comp.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value));

        var phase0 = DrawAndFly(competition, competition, 0, c.Phase0Rounds, c.Phase0Rounds);
        return DrawAndFly(phase0, competition, 1, c.Phase1Rounds, c.Phase1Flown);
    }

    // DrawPhase refuses a second live phase, so the phase-1 draw is derived from the undrawn
    // competition and folded in at position 1, as a fly-off draw will be.
    private static Competition DrawAndFly(Competition target, Competition undrawn, int phaseOrdinal, int rounds, int flown)
    {
        var drawn = undrawn.DrawPhase(rounds, [.. Enumerable.Repeat("A", rounds)], Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");
        return Enumerable.Range(1, flown).Aggregate(
            target.Apply(drawn.Value with { PhaseOrdinal = phaseOrdinal }),
            (comp, round) => comp.Apply(new TaskRoundCompleted(phaseOrdinal, round, 1, Now)));
    }

    private static ImmutableArray<DeclaredResult> Declared() => [FinaliseValidityPropertyTests.SampleDeclaredResult()];

    [Fact]
    public void Without_a_non_blank_reason_an_unmet_second_phase_is_refused_as_it_always_was()
    {
        (from c in Cases
         from reason in Gen.OneOf(null, "", "   ")
         select (c, reason))
        .Sample(t =>
        {
            var competition = Build(t.c);
            var baseline = competition.Finalise(Declared(), [], "CD", Now);
            var result = competition.Finalise(Declared(), [], "CD", Now, t.reason);

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be("finalise.notEnoughRounds");
            result.Code.Should().Be(baseline.Code);
            result.Message.Should().Be(baseline.Message);
        });
    }

    [Fact]
    public void With_a_reason_an_unmet_second_phase_finalises_naming_only_that_phase_by_position_even_when_nothing_flew_in_it()
    {
        Cases.Sample(c =>
        {
            var result = Build(c).Finalise(Declared(), [], "CD", Now, "Rain stopped the fly-off");

            result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            var unmet = result.Value.Finalisation.UnmetMinima;
            unmet.Should().ContainSingle();
            unmet[0].PhaseOrdinal.Should().Be(1);
            unmet[0].Minimum.Should().Be(ValidityMinimum.MinRounds);
            unmet[0].Required.Should().Be(c.Phase1Min);
            unmet[0].Achieved.Should().Be(c.Phase1Flown);
            result.Value.Finalisation.BelowMinimumReason.Should().Be("Rain stopped the fly-off");
        });
    }

    [Fact]
    public void The_generator_reaches_a_second_phase_with_nothing_flown_and_one_part_flown()
    {
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        Cases.Sample(c => seen[c.Phase1Flown == 0 ? "none flown" : "part flown"] = true);

        seen.Keys.Should().BeEquivalentTo("none flown", "part flown");
    }
}

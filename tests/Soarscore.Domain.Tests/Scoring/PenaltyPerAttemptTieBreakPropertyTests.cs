using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests.Scoring;

/// <summary>
/// The per-attempt arm of the declaration-order tie-break: within one flight
/// attempt, definitions tied at an exclusion group's largest contribution
/// deduct that contribution once — never the sum — and each flight attempt
/// resolves its own ties, so two attempts never collapse into one scope.
/// </summary>
public class PenaltyPerAttemptTieBreakPropertyTests
{
    private static readonly ImmutableArray<PenaltyDefinition> Definitions =
        PenaltyEnginePropertyTests.TieFixDefinitions;

    /// <summary>One recorded fact over the shared tie vocabulary: pB/pB2/pB3 tie
    /// in tieGroup, pC/oB tie in overlapGroup, pA/oC are ungrouped baselines and
    /// uX is an unmatched type.</summary>
    private static readonly Gen<(string Type, int Count)> TieFact =
        from type in Gen.OneOfConst("pA", "pB", "pB2", "pB3", "pC", "oB", "oC", "uX")
        from count in Gen.Int[0, 3]
        select (type, count);

    /// <summary>Facts recorded on one non-null flight sequence (1..5).</summary>
    private static readonly Gen<ImmutableArray<RecordedPenalty>> SingleAttemptSet =
        from sequence in Gen.Int[1, 5]
        from facts in TieFact.Array[0, 5]
        select facts
            .Select(f => new RecordedPenalty(f.Type, sequence, f.Count))
            .ToImmutableArray();

    /// <summary>Facts split across two distinct non-null flight sequences.</summary>
    private static readonly Gen<ImmutableArray<RecordedPenalty>> TwoAttemptSet =
        from first in Gen.Int[1, 4]
        from second in Gen.Int[5, 8]
        from firstFacts in TieFact.Array[0, 4]
        from secondFacts in TieFact.Array[0, 4]
        select firstFacts.Select(f => new RecordedPenalty(f.Type, first, f.Count))
            .Concat(secondFacts.Select(f => new RecordedPenalty(f.Type, second, f.Count)))
            .ToImmutableArray();

    /// <summary>
    /// Independent re-derivation of the exclusion semantics over the shared tie
    /// vocabulary: accrue each (definition, flight sequence) pair, then, per
    /// flight sequence, charge a definition only if it holds the largest
    /// contribution in every exclusion group it belongs to, ties going to the
    /// earlier-declared definition. Also reports the sum of all accrued
    /// contributions and how many group ties were seen, so a test can assert
    /// that a tie deducts less than the sum and that the generators reach ties.
    /// </summary>
    private static (decimal Deduction, decimal TotalAccrued, int Ties) Oracle(
        ImmutableArray<RecordedPenalty> penalties)
    {
        var declarationOrder = Definitions
            .Select((definition, index) => (definition, index))
            .ToDictionary(x => x.definition, x => x.index);

        var accrued = new Dictionary<(PenaltyDefinition Def, int? Sequence), decimal>();
        foreach (var group in penalties.GroupBy(p => (p.InfractionType, p.FlightSequence)))
        {
            var definition = Definitions.FirstOrDefault(d => d.InfractionType == group.Key.InfractionType);
            if (definition is null)
                continue;   // unmatched infraction type — skipped by the engine

            var points = definition.Effects
                .Single(e => e.Effect == PenaltyEffect.DeductPoints).Points!.Value;
            accrued[(definition, group.Key.FlightSequence)] =
                definition.Accrual == PenaltyAccrual.PerOccurrence
                    ? points * group.Sum(p => p.OccurrenceCount)
                    : points;
        }

        var deduction = 0m;
        var ties = 0;

        foreach (var scope in accrued.GroupBy(kv => kv.Key.Sequence))
        {
            var contributions = scope.ToDictionary(kv => kv.Key.Def, kv => kv.Value);

            var groups = new Dictionary<string, List<(PenaltyDefinition Def, decimal Contribution)>>();
            foreach (var (definition, contribution) in contributions)
            {
                if (contribution <= 0)
                    continue;

                foreach (var name in definition.ExclusionGroups)
                {
                    if (!groups.TryGetValue(name, out var members))
                        groups[name] = members = [];
                    members.Add((definition, contribution));
                }
            }

            var winners = new Dictionary<string, PenaltyDefinition>();
            foreach (var (name, members) in groups)
            {
                var largest = members.Max(m => m.Contribution);
                var tied = members.Where(m => m.Contribution == largest).ToList();
                if (tied.Count > 1)
                    ties++;

                winners[name] = tied.OrderBy(m => declarationOrder[m.Def]).First().Def;
            }

            foreach (var (definition, contribution) in contributions)
            {
                var suppressed = contribution > 0
                    && definition.ExclusionGroups.Length > 0
                    && !definition.ExclusionGroups.All(g => winners[g].Equals(definition));
                if (!suppressed)
                    deduction += contribution;
            }
        }

        return (deduction, accrued.Values.Sum(), ties);
    }

    /// <summary>
    /// EX-6 pinned shape: pB and pB2 both accrue 100 in tieGroup on flight 1.
    /// pB is declared first and alone survives, so the tie deducts 100, never
    /// 200, while the ungrouped pA still deducts its full 100. The same holds
    /// when a PerOccurrence and a OncePerAttempt member tie (pB vs pB3).
    /// </summary>
    [Fact]
    public void EX6_SameAttemptTie_deducts_the_tied_contribution_once()
    {
        var tieWithUngrouped = new[]
        {
            new RecordedPenalty("pB", 1, 1),    // 100 in tieGroup
            new RecordedPenalty("pB2", 1, 1),   // 100 in tieGroup — tied with pB
            new RecordedPenalty("pA", 1, 2),    // 2 × 50, ungrouped
        }.ToImmutableArray();

        PenaltyEngine.ApplyAggregatePenalties(1000m, tieWithUngrouped, Definitions)
            .Deduction.Should().Be(200m, "one 100 survivor in tieGroup plus pA's 100");

        var tieAcrossAccruals = new[]
        {
            new RecordedPenalty("pB", 2, 1),    // 100 PerOccurrence
            new RecordedPenalty("pB3", 2, 1),   // 100 OncePerAttempt — tied with pB
        }.ToImmutableArray();

        PenaltyEngine.ApplyAggregatePenalties(1000m, tieAcrossAccruals, Definitions)
            .Deduction.Should().Be(100m);
    }

    /// <summary>
    /// EX-6: on one flight attempt the engine's deduction equals the per-attempt
    /// oracle on every sampled set, and a set containing a group tie deducts
    /// strictly less than the sum of its accrued contributions — the tied loser
    /// is suppressed, never added.
    /// </summary>
    [Fact]
    public void EX6_SameAttemptTie_property_engine_matches_the_per_attempt_oracle()
    {
        SingleAttemptSet.Sample(penalties =>
        {
            var (expected, totalAccrued, ties) = Oracle(penalties);

            var deduction = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, Definitions)
                .Deduction;

            deduction.Should().Be(expected);

            if (ties > 0)
            {
                deduction.Should().BeLessThan(totalAccrued,
                    "a tie suppresses the tied loser instead of adding it");
            }
        });
    }

    /// <summary>
    /// EX-7 pinned shape: the same tie pair on flights 1 and 2 deducts 100 per
    /// attempt — 250 with pA's 50, never 150 (attempts collapsed into one scope)
    /// and never 350 (the tie left unbroken).
    /// </summary>
    [Fact]
    public void EX7_TieBreakIsPerAttempt_same_tie_pair_on_two_flights_deducts_once_each()
    {
        var penalties = new[]
        {
            new RecordedPenalty("pB", 1, 1),
            new RecordedPenalty("pB2", 1, 1),
            new RecordedPenalty("pB", 2, 1),
            new RecordedPenalty("pB2", 2, 1),
            new RecordedPenalty("pA", 2, 1),    // ungrouped, 50
        }.ToImmutableArray();

        PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, Definitions)
            .Deduction.Should().Be(250m);
    }

    /// <summary>
    /// EX-7: across two flight attempts the engine's deduction equals the
    /// per-attempt oracle on every sampled set, so each attempt resolves its own
    /// ties and a definition suppressed on one attempt still deducts on the
    /// other.
    /// </summary>
    [Fact]
    public void EX7_TieBreakIsPerAttempt_property_engine_matches_the_per_attempt_oracle()
    {
        TwoAttemptSet.Sample(penalties =>
        {
            var (expected, _, _) = Oracle(penalties);

            PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, Definitions)
                .Deduction.Should().Be(expected);
        });
    }

    /// <summary>
    /// Generator coverage: both per-attempt generators must actually produce
    /// ties, and every record they produce must sit on a non-null flight
    /// sequence — so a passing EX-6/EX-7 is a tie-break assertion, not an empty
    /// sweep.
    /// </summary>
    [Fact]
    public void EX6b_Classify_per_attempt_generators_produce_ties_on_non_null_sequences()
    {
        var singleAttemptTies = 0;
        var twoAttemptTies = 0;

        SingleAttemptSet.Sample(penalties =>
        {
            penalties.Where(p => p.FlightSequence is null).Should().BeEmpty();

            if (Oracle(penalties).Ties > 0)
                singleAttemptTies++;
        }, iter: 2000);

        TwoAttemptSet.Sample(penalties =>
        {
            penalties.Where(p => p.FlightSequence is null).Should().BeEmpty();

            if (Oracle(penalties).Ties > 0)
                twoAttemptTies++;
        }, iter: 2000);

        singleAttemptTies.Should().BeGreaterThan(0);
        twoAttemptTies.Should().BeGreaterThan(0);
    }
}

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>PenaltyEngine properties over pure-deduct definitions with overlapping exclusion groups gA/gB,
/// ungrouped baselines and an undefined type "uX"; the Zero* co-definition is asserted separately.</summary>
public class PenaltyEnginePropertyTests
{
    private const decimal OrderProbeRawScore = 2000m;

    private static PenaltyDefinition Deduct(
        string infractionType, decimal points, PenaltyAccrual accrual, string[] exclusionGroups) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            ExclusionGroups = [.. exclusionGroups],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    private static readonly ImmutableArray<PenaltyDefinition> PureDeductDefinitions =
    [
        Deduct("pA", 50m, PenaltyAccrual.PerOccurrence, []),
        Deduct("pB", 180m, PenaltyAccrual.PerOccurrence, ["gA"]),
        Deduct("pC", 500m, PenaltyAccrual.PerOccurrence, ["gA", "gB"]),
        Deduct("oB", 320m, PenaltyAccrual.OncePerAttempt, ["gB"]),
        Deduct("oC", 125m, PenaltyAccrual.OncePerAttempt, []),
    ];

    private static readonly ImmutableArray<PenaltyDefinition> DefinitionsWithZeroCoDef =
    [
        .. PureDeductDefinitions,
        new()
        {
            InfractionType = "zeroDef",
            Effects =
            [
                new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000m),
            ],
        },
    ];

    private static readonly Gen<(string Type, int Count)> RecordedFact =
        from type in Gen.OneOf("pA", "pB", "pC", "oB", "oC", "uX")
        from count in Gen.Int[0, 3]
        select (type, count);

    private static readonly Gen<ImmutableArray<RecordedPenalty>> RecordedSet =
        RecordedFact.Array[0, 5].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, null, f.Count)).ToImmutableArray());

    private static readonly Gen<decimal> StartingRaw =
        Gen.Int[0, 100_000].Select(i => i / 100m);

    private static TaskResult ValidResult(decimal rawScore) =>
        new(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: rawScore);

    // ============================================================ P-RawSymmetry

    /// <summary>P-RawSymmetry: the raw stage's deduction equals the aggregate stage's, except that the raw
    /// stage clamps at zero. Sampled without the Zero* co-definition so zeroing cannot mask it.</summary>
    [Fact]
    public void P_RawSymmetry_raw_stage_deduction_matches_aggregate_modulo_floor()
    {
        (from raw in StartingRaw
         from penalties in RecordedSet
         select (raw, penalties))
        .Sample(t =>
        {
            var (raw, penalties) = t;

            var expectedDeduction = PenaltyEngine.ApplyAggregatePenalties(
                raw, penalties, PureDeductDefinitions).Deduction;

            var actual = PenaltyEngine.ApplyRawPenalties(
                ValidResult(raw), penalties, PureDeductDefinitions).Result;

            actual.State.Should().Be(TaskResultState.Valid);
            actual.RawScore.Should().Be(Math.Max(0m, raw - expectedDeduction));
            actual.Selection.Should().NotBeNull();
        });
    }

    /// <summary>P-RawSymmetry, zero branch: a matched definition with a Zero* effect makes the raw stage
    /// zero (NoResult, RawScore 0, no Selection) while the aggregate stage still accrues it.</summary>
    [Fact]
    public void P_RawSymmetry_zero_carrying_definition_yields_no_result_while_aggregate_still_accrues()
    {
        (from raw in StartingRaw
         from extras in RecordedFact.Array[0, 4]
         from zeroOccurrences in Gen.Int[1, 3]
         select (raw,
             extras.Select(f => new RecordedPenalty(f.Type, null, f.Count))
                 .Append(new RecordedPenalty("zeroDef", null, zeroOccurrences))
                 .ToImmutableArray()))
        .Sample(t =>
        {
            var (raw, penalties) = t;

            var rawApplied = PenaltyEngine.ApplyRawPenalties(
                ValidResult(raw), penalties, DefinitionsWithZeroCoDef).Result;

            rawApplied.State.Should().Be(TaskResultState.NoResult);
            rawApplied.RawScore.Should().Be(0m);
            rawApplied.Selection.Should().BeNull();

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(
                raw, penalties, DefinitionsWithZeroCoDef);

            // zeroDef is groupless and OncePerAttempt, so it always survives
            // with exactly 1000; any further pure-deduct survivors only add.
            aggregate.Deduction.Should().BeGreaterThanOrEqualTo(1000m);
        });
    }

    // ==================================================== P-RawOrderIndependence

    /// <summary>P-RawOrderIndependence: the TaskResult is invariant under any permutation of the recorded
    /// penalties. One shared input instance keeps full record equality well-defined.</summary>
    [Fact]
    public void P_RawOrderIndependence_task_result_invariant_under_penalty_record_permutation()
    {
        (from penalties in RecordedSet
         from permutedA in Gen.Shuffle(penalties.ToArray())
         from permutedB in Gen.Shuffle(penalties.ToArray())
         select (penalties, permutedA, permutedB))
        .Sample(t =>
        {
            var input = ValidResult(OrderProbeRawScore);
            var original = PenaltyEngine.ApplyRawPenalties(input, t.penalties, PureDeductDefinitions).Result;
            var reorderedA = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedA], PureDeductDefinitions).Result;
            var reorderedB = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedB], PureDeductDefinitions).Result;

            foreach (var reordered in new[] { reorderedA, reorderedB })
            {
                reordered.Should().Be(original);
                reordered.State.Should().Be(original.State);
                reordered.RawScore.Should().Be(original.RawScore);
                reordered.Selection.Should().Be(original.Selection);
            }
        });
    }

    // A definition dominated in one group is suppressed from all, so a group can deduct 0:
    // tieS/tieC/big reach that boundary through a tie, domA/domB/domZ through strict dominance.
    private static readonly ImmutableArray<PenaltyDefinition> BoundaryDefinitions =
    [
        Deduct("tieS", 300m, PenaltyAccrual.PerOccurrence, ["gT"]),              // declared first — wins gT ties
        Deduct("tieC", 300m, PenaltyAccrual.PerOccurrence, ["gT", "gO"]),        // loses gT ties → suppressed
        Deduct("bigO", 400m, PenaltyAccrual.PerOccurrence, ["gO"]),              // outranks tieC in gO
        Deduct("domA", 100m, PenaltyAccrual.PerOccurrence, ["gA", "gB"]),
        Deduct("domB", 100m, PenaltyAccrual.PerOccurrence, ["gA", "gB"]),
        Deduct("domZ", 500m, PenaltyAccrual.PerOccurrence, ["gB"]),              // dominates gA's members in gB
    ];

    private static readonly Gen<(string Type, int Count)> BoundaryFact =
        from type in Gen.OneOf("tieS", "tieC", "bigO", "domA", "domB", "domZ")
        from count in Gen.Int[0, 3]
        select (type, count);

    private static readonly Gen<ImmutableArray<RecordedPenalty>> BoundaryRecordedSet =
        BoundaryFact.Array[0, 5].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, null, f.Count)).ToImmutableArray());

    /// <summary>Independent oracle: per scope, a definition survives only if it wins every group it belongs
    /// to (ties to the earlier declaration). Also labels the boundary shapes each set contains.</summary>
    private static (decimal Deduction, string[] Labels) BoundaryOracle(
        ImmutableArray<RecordedPenalty> penalties)
    {
        var contribution = BoundaryDefinitions.ToDictionary(
            d => d,
            d => d.Effects[0].Points!.Value *
                 penalties.Where(p => p.InfractionType == d.InfractionType).Sum(p => p.OccurrenceCount));
        var order = BoundaryDefinitions.Select((d, i) => (d, i)).ToDictionary(x => x.d, x => x.i);

        var active = BoundaryDefinitions
            .Where(d => d.ExclusionGroups.Length > 0 && contribution[d] > 0).ToArray();
        var members = active.SelectMany(d => d.ExclusionGroups.Select(g => (g, d)))
            .GroupBy(x => x.g).ToDictionary(g => g.Key, g => g.Select(x => x.d).ToArray());
        var winner = members.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.OrderByDescending(d => contribution[d]).ThenBy(d => order[d]).First());
        bool WinsEveryGroup(PenaltyDefinition d) => d.ExclusionGroups.All(g => winner[g].Equals(d));

        var survivors = active.Where(WinsEveryGroup).ToArray();
        var deduction = survivors.Sum(d => contribution[d]);

        var labels = new List<string>();
        if (active.Any(d => d.ExclusionGroups.Length > 1))
            labels.Add("OverlappingGroupBoundary");
        foreach (var (group, groupMembers) in members)
        {
            if (groupMembers.Any(survivors.Contains))
                continue; // the group's winner survived the conjunction
            // hole: the group's winner was suppressed by another group it lost.
            var groupWinner = winner[group];
            var strict = groupWinner.ExclusionGroups
                .Where(g => !winner[g].Equals(groupWinner))
                .Any(g => members[g].Any(m => contribution[m] > contribution[groupWinner]));
            labels.Add(strict ? "StrictlyDominatedHole" : "TieInducedHole");
        }

        return (deduction, [.. labels]);
    }

    /// <summary>The engine's deduction equals the conjunctive oracle on every case, including the hole
    /// cases where a group's contribution is entirely absent from the total.</summary>
    [Fact]
    public void P_BoundaryOracle_engine_deduction_matches_the_conjunctive_oracle_on_every_case()
    {
        (from penalties in BoundaryRecordedSet select penalties)
        .Sample(penalties =>
        {
            var (oracle, labels) = BoundaryOracle(penalties);
            PenaltyEngine.ApplyAggregatePenalties(0m, penalties, BoundaryDefinitions)
                .Deduction.Should().Be(oracle);

            if (labels.Contains("StrictlyDominatedHole") || labels.Contains("TieInducedHole"))
            {
                // A holed group charges nothing: the deduction is strictly less
                // than the sum of all accrued contributions.
                PenaltyEngine.ApplyAggregatePenalties(0m, penalties, BoundaryDefinitions)
                    .Deduction.Should().BeLessThan(
                        BoundaryDefinitions.Sum(d => d.Effects[0].Points!.Value *
                            penalties.Where(p => p.InfractionType == d.InfractionType)
                                     .Sum(p => p.OccurrenceCount)));
            }
        });
    }

    /// <summary>Hand-built cases: the classifier labels both hole shapes and the plain overlap boundary,
    /// with the engine total anchored to the hand-derived value.</summary>
    [Fact]
    public void Classify_boundary_generator_produces_both_hole_shapes_and_the_overlap_boundary()
    {
        // Strictly dominated: domA loses gB strictly (domZ = 500) → suppressed
        // → gA empties → the engine charges domZ's 500 only.
        var strictlyDominated = new[] { new RecordedPenalty("domA", null, 1), new RecordedPenalty("domZ", null, 1) }.ToImmutableArray();
        var (strictDeduction, strictLabels) = BoundaryOracle(strictlyDominated);
        strictDeduction.Should().Be(500m);
        strictLabels.Should().Equal("OverlappingGroupBoundary", "StrictlyDominatedHole");
        PenaltyEngine.ApplyAggregatePenalties(0m, strictlyDominated, BoundaryDefinitions)
            .Deduction.Should().Be(500m);

        // Tie-induced: tieS and tieC tie at 300 in gT, tieS wins by declaration order,
        // so tieC's other group empties and the engine charges 300 only.
        var tieInduced = new[] { new RecordedPenalty("tieS", null, 1), new RecordedPenalty("tieC", null, 1) }.ToImmutableArray();
        var (tieDeduction, tieLabels) = BoundaryOracle(tieInduced);
        tieDeduction.Should().Be(300m);
        tieLabels.Should().Equal("OverlappingGroupBoundary", "TieInducedHole");
        PenaltyEngine.ApplyAggregatePenalties(0m, tieInduced, BoundaryDefinitions)
            .Deduction.Should().Be(300m);

        // Plain overlap: with bigO recorded, gO's winner (400) survives, so no
        // hole — the tie pair's overlap is exercised without one.
        var plainOverlap = new[] { new RecordedPenalty("tieS", null, 1), new RecordedPenalty("tieC", null, 1), new RecordedPenalty("bigO", null, 1) }.ToImmutableArray();
        var (plainDeduction, plainLabels) = BoundaryOracle(plainOverlap);
        plainDeduction.Should().Be(700m);
        plainLabels.Should().Equal("OverlappingGroupBoundary");

        // Overlap without a hole: a multi-group definition that wins every
        // group it belongs to survives charged once.
        var winningOverlap = new[] { new RecordedPenalty("domA", null, 1) }.ToImmutableArray();
        var (winningDeduction, winningLabels) = BoundaryOracle(winningOverlap);
        winningDeduction.Should().Be(100m);
        winningLabels.Should().Equal("OverlappingGroupBoundary");
    }

    // ================================= F3F.1.10 cap properties (CAP-1..CAP-7)
    // The cap binds per flight attempt, so oracles are per (definition, FlightSequence).

    private static PenaltyDefinition Capped(
        string infractionType, decimal points, PenaltyAccrual accrual, string[] exclusionGroups, decimal? cap) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            ExclusionGroups = [.. exclusionGroups],
            MaxDeduction = cap,
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    /// <summary>cap: null (no cap) or a positive value 1..2500.</summary>
    private static readonly Gen<decimal?> CapGen =
        Gen.Int[-1, 2500].Select(i => i <= 0 ? (decimal?)null : i);

    private static RecordedPenalty Rec(string infractionType, int? flightSequence, int count) =>
        new(infractionType, flightSequence, count);

    private static decimal CappedContribution(decimal points, int occurrences, PenaltyAccrual accrual, decimal? cap)
    {
        decimal accrued;
        if (accrual == PenaltyAccrual.PerOccurrence)
        {
            accrued = points * occurrences;
        }
        else
        {
            accrued = occurrences > 0 ? points : 0m;
        }

        return cap.HasValue ? Math.Min(accrued, cap.Value) : accrued;
    }

    /// <summary>CAP-1: each per-(definition, FlightSequence) TotalDeduction never exceeds MaxDeduction,
    /// whatever the count or accrual mode.</summary>
    [Fact]
    public void CAP1_PerDefinitionCap_per_attempt_accrual_never_exceeds_MaxDeduction()
    {
        (from points in Gen.Int[1, 200]
         from occurrences in Gen.Int[0, 25]
         from cap in CapGen
         from perOccurrence in Gen.Bool
         from hasSequence in Gen.Bool
         select (points, occurrences, cap, perOccurrence, hasSequence))
        .Sample(t =>
        {
            var (points, occurrences, cap, perOccurrence, hasSequence) = t;
            var def = Capped("x", points,
                perOccurrence ? PenaltyAccrual.PerOccurrence : PenaltyAccrual.OncePerAttempt,
                [], cap);
            var seq = hasSequence ? 1 : (int?)null;
            var accrual = perOccurrence ? PenaltyAccrual.PerOccurrence : PenaltyAccrual.OncePerAttempt;
            ImmutableArray<RecordedPenalty> penalties = [.. Enumerable.Range(0, occurrences).Select(_ => Rec("x", seq, 1))];

            var expected = CappedContribution(points, occurrences, accrual, cap);

            var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [def]);

            result.Deduction.Should().Be(expected);
        });
    }

    /// <summary>CAP-2: a null MaxDeduction means no cap.</summary>
    [Fact]
    public void CAP2_NullCap_keeps_existing_accrual_exactly()
    {
        (from points in Gen.Int[1, 200]
         from occurrences in Gen.Int[0, 25]
         from perOccurrence in Gen.Bool
         select (points, occurrences, perOccurrence))
        .Sample(t =>
        {
            var (points, occurrences, perOccurrence) = t;
            var accrual = perOccurrence ? PenaltyAccrual.PerOccurrence : PenaltyAccrual.OncePerAttempt;
            var def = Capped("x", points, accrual, [], null);
            ImmutableArray<RecordedPenalty> penalties = [.. Enumerable.Range(0, occurrences).Select(_ => Rec("x", null, 1))];

            var expected = CappedContribution(points, occurrences, accrual, null);

            var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [def]);

            result.Deduction.Should().Be(expected);
        });
    }

    /// <summary>CAP-3: a group's survivor is the largest capped contribution, bounded by its own cap,
    /// ties to the first-declared definition; never a sum of members.</summary>
    [Fact]
    public void CAP3_GroupSurvivor_is_largest_capped_contribution_tie_by_declaration_order()
    {
        (from pa in Gen.Int[10, 300]
         from na in Gen.Int[0, 12]
         from pb in Gen.Int[10, 300]
         from nb in Gen.Int[0, 12]
         from ca in CapGen
         from cb in CapGen
         select (pa, na, pb, nb, ca, cb))
        .Sample(t =>
        {
            var (pa, na, pb, nb, ca, cb) = t;
            var a = Capped("a", pa, PenaltyAccrual.PerOccurrence, ["g"], ca);   // declared first
            var b = Capped("b", pb, PenaltyAccrual.PerOccurrence, ["g"], cb);   // declared second
            var penalties = Enumerable.Range(0, na).Select(_ => Rec("a", null, 1))
                .Concat(Enumerable.Range(0, nb).Select(_ => Rec("b", null, 1)))
                .ToImmutableArray();

            var cappedA = CappedContribution(pa, na, PenaltyAccrual.PerOccurrence, ca);
            var cappedB = CappedContribution(pb, nb, PenaltyAccrual.PerOccurrence, cb);
            var expected = cappedA >= cappedB ? cappedA : cappedB;   // tie → first-declared a

            var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [a, b]);

            result.Deduction.Should().Be(expected, $"cappedA={cappedA}, cappedB={cappedB}");
        });
    }

    /// <summary>CAP-4: suppression follows the largest capped contribution, so a cap may reorder the winner;
    /// losers contribute nothing.</summary>
    [Fact]
    public void CAP4_cap_reorders_group_winner_to_the_smaller_uncapped_contribution()
    {
        // a: 100 x 5 = 500 capped to 100; b: 200 uncapped. The cap makes b the winner: 200, not 500.
        var a = Capped("a", 100m, PenaltyAccrual.PerOccurrence, ["g"], 100m);
        var b = Capped("b", 200m, PenaltyAccrual.OncePerAttempt, ["g"], null);
        var penalties = new[] { Rec("a", null, 5), Rec("b", null, 1) }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [a, b]);

        result.Deduction.Should().Be(200m, "the cap reorders the group winner: b(200) beats capped a(100)");
    }

    [Fact]
    public void CAP4_generated_suppression_follows_the_largest_capped_contribution()
    {
        (from pa in Gen.Int[50, 300]
         from na in Gen.Int[1, 6]
         from pb in Gen.Int[50, 300]
         from nb in Gen.Int[1, 6]
         from ca in CapGen
         from cb in CapGen
         select (pa, na, pb, nb, ca, cb))
        .Sample(t =>
        {
            var (pa, na, pb, nb, ca, cb) = t;
            var a = Capped("a", pa, PenaltyAccrual.PerOccurrence, ["g"], ca);
            var b = Capped("b", pb, PenaltyAccrual.OncePerAttempt, ["g"], cb);
            var penalties = new[] { Rec("a", null, na), Rec("b", null, nb) }.ToImmutableArray();

            var cappedA = CappedContribution(pa, na, PenaltyAccrual.PerOccurrence, ca);
            var cappedB = CappedContribution(pb, nb, PenaltyAccrual.OncePerAttempt, cb);
            var expected = Math.Max(cappedA, cappedB);

            var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [a, b]);

            result.Deduction.Should().Be(expected, $"cappedA={cappedA}, cappedB={cappedB}");
        });
    }

    /// <summary>Vocabulary with caps for CAP-5/CAP-6: mixed accruals, overlapping
    /// groups, capped and uncapped members, and ungrouped baselines.</summary>
    private static readonly ImmutableArray<PenaltyDefinition> CappedVocabulary =
    [
        Capped("cA", 100m, PenaltyAccrual.PerOccurrence, ["g1"], 500m),
        Capped("cB", 100m, PenaltyAccrual.PerOccurrence, ["g1"], 300m),
        Capped("cC", 250m, PenaltyAccrual.OncePerAttempt, ["g1", "g2"], null),
        Capped("cD", 80m, PenaltyAccrual.OncePerAttempt, ["g2"], 160m),
        Capped("cE", 50m, PenaltyAccrual.PerOccurrence, [], 200m),
    ];

    private static readonly Gen<ImmutableArray<RecordedPenalty>> CappedRecordedSet =
        (from type in Gen.OneOf("cA", "cB", "cC", "cD", "cE")
         from seq in Gen.Int[0, 2]
         from count in Gen.Int[0, 4]
         select (type, seq, count))
        .Array[0, 6]
        .Select(facts => facts
            .Select(f => Rec(f.type, f.seq == 0 ? null : f.seq, f.count))
            .ToImmutableArray());

    /// <summary>CAP-5: the deduction does not depend on the order penalties were recorded.</summary>
    [Fact]
    public void CAP5_OrderIndependence_with_capped_definitions()
    {
        (from penalties in CappedRecordedSet
         from permutedA in Gen.Shuffle(penalties.ToArray())
         from permutedB in Gen.Shuffle(penalties.ToArray())
         select (penalties, permutedA, permutedB))
        .Sample(t =>
        {
            var input = ValidResult(OrderProbeRawScore);
            var original = PenaltyEngine.ApplyRawPenalties(input, t.penalties, CappedVocabulary).Result;
            var reorderedA = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedA], CappedVocabulary).Result;
            var reorderedB = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedB], CappedVocabulary).Result;

            reorderedA.Should().Be(original);
            reorderedB.Should().Be(original);
        });
    }

    /// <summary>CAP-6: raw and aggregate stages agree with caps (a huge raw score keeps the floor idle).</summary>
    [Fact]
    public void CAP6_StageParity_with_capped_definitions()
    {
        CappedRecordedSet.Sample(penalties =>
        {
            const decimal hugeRaw = 1_000_000m;

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(hugeRaw, penalties, CappedVocabulary).Deduction;
            var raw = PenaltyEngine.ApplyRawPenalties(ValidResult(hugeRaw), penalties, CappedVocabulary).Result;

            raw.State.Should().Be(TaskResultState.Valid);
            raw.RawScore.Should().Be(hugeRaw - aggregate);
        });
    }

    /// <summary>CAP-7: ungrouped capped definitions are each bounded by their own cap, and sum.</summary>
    [Fact]
    public void CAP7_UngroupedCappedDefinitions_each_bounded_by_its_own_cap()
    {
        (from pa in Gen.Int[1, 200]
         from na in Gen.Int[1, 12]
         from ca in CapGen
         from pb in Gen.Int[1, 200]
         from nb in Gen.Int[1, 12]
         from cb in CapGen
         select (pa, na, ca, pb, nb, cb))
        .Sample(t =>
        {
            var (pa, na, ca, pb, nb, cb) = t;
            var a = Capped("ua", pa, PenaltyAccrual.PerOccurrence, [], ca);
            var b = Capped("ub", pb, PenaltyAccrual.OncePerAttempt, [], cb);
            var penalties = new[] { Rec("ua", null, na), Rec("ub", null, nb) }.ToImmutableArray();

            // ua (PerOccurrence) charges per occurrence; ub (OncePerAttempt) charges once per attempt,
            // whatever the count.
            var expected = CappedContribution(pa, na, PenaltyAccrual.PerOccurrence, ca)
                         + CappedContribution(pb, 1, PenaltyAccrual.OncePerAttempt, cb);

            var result = PenaltyEngine.ApplyAggregatePenalties(100_000m, penalties, [a, b]);

            result.Deduction.Should().Be(expected);
        });
    }

    // ================================= Tie-fix properties (EX-1..EX-5)
    // A null flight sequence is the Entry scope, never mixed with a flight attempt's.

    private sealed record ClassifyResult(
        ImmutableDictionary<string, int> GroupSizes,
        bool Tie,
        bool OverlappingGroupBoundary);

    /// <summary>Vocabulary that can tie: tieGroup and overlapGroup members, ungrouped pA/oC and unmatched uX.</summary>
    /// <remarks>Shared with <see cref="Scoring.PenaltyPerAttemptTieBreakPropertyTests"/>.</remarks>
    internal static readonly ImmutableArray<PenaltyDefinition> TieFixDefinitions =
    [
        Capped("pA", 50m, PenaltyAccrual.PerOccurrence, [], null),
        Capped("pB", 100m, PenaltyAccrual.PerOccurrence, ["tieGroup"], null),
        Capped("pB2", 100m, PenaltyAccrual.PerOccurrence, ["tieGroup"], null),
        Capped("pB3", 100m, PenaltyAccrual.OncePerAttempt, ["tieGroup"], null),
        Capped("pC", 300m, PenaltyAccrual.PerOccurrence, ["tieGroup", "overlapGroup"], null),
        Capped("oB", 300m, PenaltyAccrual.OncePerAttempt, ["overlapGroup"], null),
        Capped("oC", 125m, PenaltyAccrual.OncePerAttempt, [], null),
    ];

    private static readonly Gen<ImmutableArray<RecordedPenalty>> TieRecordedSet =
        (from type in Gen.OneOf("pA", "pB", "pB2", "pB3", "pC", "oB", "oC", "uX")
         from count in Gen.Int[0, 3]
         select (type, count))
        .Array[0, 5]
        .Select(facts => facts
            .Select(f => Rec(f.type, null, f.count))
            .ToImmutableArray());

    /// <summary>Independent classifier (no engine calls): tie = a group's max is reached by 2+ members;
    /// boundary = a group's winner is suppressed in another group.</summary>
    private static ClassifyResult Classify(ImmutableArray<RecordedPenalty> penalties)
    {
        // Accrues per record, so two oB records reach 600 and outrank pC, leaving tieGroup with no
        // survivor. This is only the generator-coverage gate; EX-1's expected deduction is the oracle.
        var accrued = new Dictionary<PenaltyDefinition, decimal>();
        foreach (var penalty in penalties)
        {
            var def = TieFixDefinitions.FirstOrDefault(d => d.InfractionType == penalty.InfractionType);
            if (def is null)
                continue;   // uX — unmatched-record skip

            var effect = def.Effects.Single();
            var contribution = def.Accrual == PenaltyAccrual.PerOccurrence
                ? effect.Points!.Value * penalty.OccurrenceCount
                : effect.Points!.Value;
            accrued[def] = accrued.GetValueOrDefault(def) + contribution;
        }

        var declarationOrder = TieFixDefinitions
            .Select((def, i) => (def, i))
            .ToDictionary(x => x.def, x => x.i);

        var groups = new Dictionary<string, List<(PenaltyDefinition Def, decimal Contribution)>>();
        foreach (var (def, total) in accrued)
        {
            if (total <= 0)
                continue;

            foreach (var groupName in def.ExclusionGroups)
            {
                if (!groups.TryGetValue(groupName, out var members))
                    groups[groupName] = members = [];
                members.Add((def, total));
            }
        }

        var tie = false;
        var groupWinner = new Dictionary<string, PenaltyDefinition>();

        foreach (var (name, members) in groups)
        {
            var max = members.Max(m => m.Contribution);
            var tied = members.Where(m => m.Contribution == max).ToList();

            if (tied.Count > 1)
                tie = true;

            groupWinner[name] = tied
                .OrderBy(m => declarationOrder[m.Def])
                .First().Def;
        }

        // A positive contribution survives only if chosen in every group it belongs to (ties by
        // declaration order); zero contributions never join group resolution.
        var survivors = new HashSet<PenaltyDefinition>(
            accrued.Keys.Where(def => accrued[def] <= 0 ||
                def.ExclusionGroups.Length == 0 ||
                def.ExclusionGroups.All(g => groupWinner[g].Equals(def))));

        var groupSizes = groups.ToImmutableDictionary(kv => kv.Key, kv => kv.Value.Count);
        return new ClassifyResult(
            groupSizes,
            tie,
            groups.Keys.Any(g => !survivors.Contains(groupWinner[g])));
    }

    /// <summary>EX-1: a single-group definition set deducts its largest accrued contribution per group,
    /// never the sum, including two- and three-way ties.</summary>
    [Fact]
    public void EX1_OneDeductionPerGroup_single_group_surviving_equals_largest_contribution()
    {
        (from raw in StartingRaw
         from penalties in TieRecordedSet
         select (raw, penalties))
        .Sample(t =>
        {
            var (raw, penalties) = t;

            var expected = ExpectedDeduction(penalties, TieFixDefinitions);

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(raw, penalties, TieFixDefinitions);

            aggregate.Deduction.Should().Be(expected);
        });
    }

    /// <summary>EX-1b: pC (in both groups, declared first) ties oB at 300 in overlapGroup
    /// and survives both, so the deduction is 300, never 600.</summary>
    [Fact]
    public void EX1b_OverlappingGroups_conjunctive_max_rule()
    {
        var penalties = new[]
        {
            Rec("pC", null, 1),
            Rec("oB", null, 1),
        }.ToImmutableArray();

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

        aggregate.Deduction.Should().Be(300m);
    }

    /// <summary>Generator coverage: TieRecordedSet must produce ties and the overlapping-group boundary.</summary>
    [Fact]
    public void EX1b_Classify_ties_and_overlapping_group_boundary_are_produced_by_the_generator()
    {
        var ties = 0;
        var boundaries = 0;

        TieRecordedSet.Sample(penalties =>
        {
            var classified = Classify(penalties);

            if (classified.Tie)
                ties++;

            if (classified.OverlappingGroupBoundary)
                boundaries++;
        }, iter: 2000);

        ties.Should().BeGreaterThan(0);
        boundaries.Should().BeGreaterThan(0);
    }

    /// <summary>EX-2: an extra penalty equal to its group's current largest never changes the deduction.</summary>
    [Fact]
    public void EX2_TiesAreNeutral_adding_equal_tie_does_not_change_deduction()
    {
        var basePenalties = new[]
        {
            Rec("pB", null, 1),   // 100 in tieGroup
            Rec("pA", null, 1),   // 50 ungrouped
        }.ToImmutableArray();

        var baseAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, basePenalties, TieFixDefinitions);

        var withTie = basePenalties.Add(Rec("pB2", null, 1));
        var withTieAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, withTie, TieFixDefinitions);
        withTieAgg.Deduction.Should().Be(baseAgg.Deduction);

        var withThreeWayTie = withTie.Add(Rec("pB3", null, 1));
        var threeWayAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, withThreeWayTie, TieFixDefinitions);
        threeWayAgg.Deduction.Should().Be(baseAgg.Deduction);

        // pB at count 3 ties pC at 300; one deduction either way, 300.
        var pBThree = new[] { Rec("pB", null, 3), Rec("pC", null, 1) }.ToImmutableArray();
        var pBThreeAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, pBThree, TieFixDefinitions);
        pBThreeAgg.Deduction.Should().Be(300m);
    }

    /// <summary>
    /// EX-3: Order independence with ties — the deduction doesn't depend on the
    /// order in which penalties were recorded.
    /// </summary>
    [Fact]
    public void EX3_OrderIndependence_deduction_invariant_under_record_permutation_with_ties()
    {
        (from penalties in TieRecordedSet
         from permutedA in Gen.Shuffle(penalties.ToArray())
         from permutedB in Gen.Shuffle(penalties.ToArray())
         select (penalties, permutedA, permutedB))
        .Sample(t =>
        {
            var input = ValidResult(OrderProbeRawScore);
            var original = PenaltyEngine.ApplyRawPenalties(input, t.penalties, TieFixDefinitions).Result;
            var reorderedA = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedA], TieFixDefinitions).Result;
            var reorderedB = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedB], TieFixDefinitions).Result;

            foreach (var reordered in new[] { reorderedA, reorderedB })
            {
                reordered.Should().Be(original);
            }

            var originalAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, t.penalties, TieFixDefinitions);
            var reorderedAAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, [.. t.permutedA], TieFixDefinitions);
            var reorderedBAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, [.. t.permutedB], TieFixDefinitions);

            reorderedAAgg.Deduction.Should().Be(originalAgg.Deduction);
            reorderedBAgg.Deduction.Should().Be(originalAgg.Deduction);
        });
    }

    /// <summary>
    /// EX-4: Stage parity holds with ties — the raw stage's surviving deduction
    /// equals the aggregate stage's (modulo the D4 floor).
    /// </summary>
    [Fact]
    public void EX4_StageParityHoldsWithTies_raw_and_aggregate_match_modulo_floor()
    {
        (from raw in StartingRaw
         from penalties in TieRecordedSet
         select (raw, penalties))
        .Sample(t =>
        {
            var (raw, penalties) = t;

            var expectedDeduction = PenaltyEngine.ApplyAggregatePenalties(raw, penalties, TieFixDefinitions).Deduction;

            var actual = PenaltyEngine.ApplyRawPenalties(ValidResult(raw), penalties, TieFixDefinitions).Result;

            actual.State.Should().Be(TaskResultState.Valid);
            actual.RawScore.Should().Be(Math.Max(0m, raw - expectedDeduction));
            actual.Selection.Should().NotBeNull();
        });
    }

    /// <summary>EX-5: a definition in no exclusion group deducts its full accrued contribution.</summary>
    [Fact]
    public void EX5_UngroupedPenaltiesUntouched_always_deduct_full_amount()
    {
        var penalties = new[]
        {
            Rec("pA", null, 2),
            Rec("oC", null, 1),
            Rec("pB", null, 1),   // tieGroup — may or may not survive
        }.ToImmutableArray();

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

        aggregate.Deduction.Should().BeGreaterThanOrEqualTo(225m);
    }

    /// <summary>Independent oracle over TieFixDefinitions: per-group max with declaration-order tie-break,
    /// conjunctive survival, ungrouped always survive.</summary>
    private static decimal ExpectedDeduction(ImmutableArray<RecordedPenalty> penalties, ImmutableArray<PenaltyDefinition> definitions)
    {
        // Accrue per (definition, FlightSequence) as the engine does: PerOccurrence charges points
        // times the summed counts; OncePerAttempt charges once per group.
        var accrued = new Dictionary<PenaltyDefinition, decimal>();
        foreach (var group in penalties.GroupBy(p => (p.InfractionType, p.FlightSequence)))
        {
            var def = definitions.FirstOrDefault(d => d.InfractionType == group.Key.InfractionType);
            if (def is null)
                continue;

            var effect = def.Effects.Single(e => e.Effect == PenaltyEffect.DeductPoints);
            var totalOccurrences = group.Sum(p => p.OccurrenceCount);
            var contribution = def.Accrual == PenaltyAccrual.PerOccurrence
                ? effect.Points!.Value * totalOccurrences
                : effect.Points!.Value;
            accrued[def] = contribution;   // the EX samples record on a single (null) scope
        }

        var declarationOrder = definitions
            .Select((def, i) => (def, i))
            .ToDictionary(x => x.def, x => x.i);

        var groups = new Dictionary<string, List<(PenaltyDefinition Def, decimal Contribution)>>();
        foreach (var (def, total) in accrued)
        {
            if (total <= 0)
                continue;

            foreach (var groupName in def.ExclusionGroups)
            {
                if (!groups.TryGetValue(groupName, out var members))
                    groups[groupName] = members = [];
                members.Add((def, total));
            }
        }

        var groupWinner = new Dictionary<string, PenaltyDefinition>();
        foreach (var (name, members) in groups)
        {
            var max = members.Max(m => m.Contribution);
            groupWinner[name] = members
                .Where(m => m.Contribution == max)
                .OrderBy(m => declarationOrder[m.Def])
                .First().Def;
        }

        var deduction = 0m;
        foreach (var (def, total) in accrued)
        {
            if (total <= 0)
                continue;

            if (def.ExclusionGroups.Length == 0 ||
                def.ExclusionGroups.All(g => groupWinner[g].Equals(def)))
            {
                deduction += total;
            }
        }

        return deduction;
    }
}

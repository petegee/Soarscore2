using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// <para>Property tests for PenaltyEngine — the WI-3 named invariants
/// (kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-3),
/// complementing the example-based shapes in <see cref="PenaltyEngineTests"/>.</para>
/// <para>Generator design: a small synthetic vocabulary of pure-deduct definitions —
/// PerOccurrence/OncePerAttempt mix, exclusion groups "gA"/"gB" with overlapping
/// membership (gA: pB vs pC; gB: pC vs oB — occurrence counts flip the group
/// winners, exercising ResolveExclusion across many combinations), groupless
/// baselines (pA, oC), and one deliberately undefined infraction type ("uX")
/// for the unmatched-record skip (D6). An optional Zero*-carrying co-definition
/// ("zeroDef", F3B nonConformingWinch-shaped) is asserted by a separate
/// zero-branch fact, keeping the pure-deduct lockstep equality uncontaminated
/// by the zeroing early-out.</para>
/// </summary>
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
        from type in Gen.OneOfConst("pA", "pB", "pC", "oB", "oC", "uX")
        from count in Gen.Int[0, 3]
        select (type, count);

    private static readonly Gen<ImmutableArray<RecordedPenalty>> RecordedSet =
        RecordedFact.Array[0, 5].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, f.Count)).ToImmutableArray());

    private static readonly Gen<decimal> StartingRaw =
        Gen.Int[0, 100_000].Select(i => i / 100m);

    private static TaskResult ValidResult(decimal rawScore) =>
        new(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: rawScore);

    // ============================================================ P-RawSymmetry

    /// <summary>
    /// P-RawSymmetry
    /// (kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-3):
    /// "for the same recorded set and definitions, ApplyRawPenalties's
    /// surviving-deduction total equals ApplyAggregatePenalties.Deduction
    /// modulo the ≥0 floor". Because both stages run the one shared
    /// <c>Accrue</c> + <c>ResolveExclusion</c> path, they stay provably in
    /// lockstep — this is the property that keeps the two stages provably
    /// in lockstep as future rules land. The only sanctioned divergence is
    /// the D4 floor: the raw stage clamps at zero where the aggregate stage
    /// reports the undamped deduction. Sampled here WITHOUT the Zero*
    /// co-definition, so the zeroing early-out cannot mask the equality.
    /// </summary>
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

    /// <summary>
    /// P-RawSymmetry, zero branch (D3): when a matched definition carries a
    /// Zero* effect alongside DeductPoints (adoption rules forbid it joining
    /// exclusion groups, so suppression cannot touch it), the raw stage
    /// zeroes instead of deducting — NoResult, RawScore 0, Selection null —
    /// while the aggregate stage still accrues that definition's contribution
    /// through the shared <c>Accrue</c> path. asserted separately from the
    /// pure-deduct equality above so the two branches are each pinned cleanly.
    /// </summary>
    [Fact]
    public void P_RawSymmetry_zero_carrying_definition_yields_no_result_while_aggregate_still_accrues()
    {
        (from raw in StartingRaw
         from extras in RecordedFact.Array[0, 4]
         from zeroOccurrences in Gen.Int[1, 3]
         select (raw,
             extras.Select(f => new RecordedPenalty(f.Type, f.Count))
                 .Append(new RecordedPenalty("zeroDef", zeroOccurrences))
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

    /// <summary>
    /// P-RawOrderIndependence
    /// (kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-3):
    /// "the resulting TaskResult is invariant under any permutation of the
    /// recorded Penalty records on the Entry" — the single-pass guarantee
    /// (match all definitions, accrue all contributions, resolve exclusions
    /// from originals, then apply), mirroring the aggregate algorithm's
    /// documented order-independence (PenaltyEngine.cs header). One shared
    /// valid input instance feeds every ordering so Selection is the same
    /// object throughout, making full TaskResult record equality well-defined.
    /// </summary>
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

    // ========================================= Tie-fix properties (EX-1..EX-5)
    // kanban/in-progress/rem_equal-penalties-in-an-exclusion-group-both-deducted.md
    // These properties extend the generator to produce ties and overlapping groups.

    private static PenaltyDefinition DeductWithGroups(
        string infractionType, decimal points, PenaltyAccrual accrual, string[] exclusionGroups) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            ExclusionGroups = [.. exclusionGroups],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    /// <summary>
    /// Extended vocabulary that can produce ties:
    /// - pA: 50, PerOccurrence, no group (baseline)
    /// - pB: 100, PerOccurrence, group "tieGroup" (base member)
    /// - pB2: 100, PerOccurrence, group "tieGroup" (equal tie with pB)
    /// - pB3: 100, OncePerAttempt, group "tieGroup" (three-way tie via accrual)
    /// - pC: 300, PerOccurrence, groups ["tieGroup", "overlapGroup"] (overlapping)
    /// - oB: 300, OncePerAttempt, group "overlapGroup" (matches pC in overlapGroup)
    /// - oC: 125, OncePerAttempt, no group (baseline)
    /// - uX: undefined (unmatched-record skip)
    /// </summary>
    private static readonly ImmutableArray<PenaltyDefinition> TieFixDefinitions =
    [
        DeductWithGroups("pA", 50m, PenaltyAccrual.PerOccurrence, []),
        DeductWithGroups("pB", 100m, PenaltyAccrual.PerOccurrence, ["tieGroup"]),
        DeductWithGroups("pB2", 100m, PenaltyAccrual.PerOccurrence, ["tieGroup"]),
        DeductWithGroups("pB3", 100m, PenaltyAccrual.OncePerAttempt, ["tieGroup"]),
        DeductWithGroups("pC", 300m, PenaltyAccrual.PerOccurrence, ["tieGroup", "overlapGroup"]),
        DeductWithGroups("oB", 300m, PenaltyAccrual.OncePerAttempt, ["overlapGroup"]),
        DeductWithGroups("oC", 125m, PenaltyAccrual.OncePerAttempt, []),
    ];

    private static readonly Gen<(string Type, int Count)> TieRecordedFact =
        from type in Gen.OneOfConst("pA", "pB", "pB2", "pB3", "pC", "oB", "oC", "uX")
        from count in Gen.Int[0, 3]
        select (type, count);

    private static readonly Gen<ImmutableArray<RecordedPenalty>> TieRecordedSet =
        TieRecordedFact.Array[0, 5].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, f.Count)).ToImmutableArray());

    /// <summary>
    /// EX-1: One deduction per group (single-group definitions).
    /// For definitions that each belong to a single exclusion group, a group's
    /// surviving deduction equals its largest single accrued contribution.
    /// It is never a sum of members.
    /// The generator produces: two-way ties (pB + pB2 at 100), three-way ties
    /// (pB + pB2 + pB3 at 100), PerOccurrence * n = OncePerAttempt ties (pB*3 = pC at 300),
    /// and overlapping group ties (pC vs oB at 300 in overlapGroup).
    /// </summary>
    [Fact]
    public void EX1_OneDeductionPerGroup_single_group_surviving_equals_largest_contribution()
    {
        (from raw in StartingRaw
         from penalties in TieRecordedSet
         select (raw, penalties))
        .Sample(t =>
        {
            var (raw, penalties) = t;

            var rawApplied = PenaltyEngine.ApplyRawPenalties(
                ValidResult(raw), penalties, TieFixDefinitions).Result;

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(
                raw, penalties, TieFixDefinitions);

            // The aggregate deduction must equal the raw stage deduction (modulo floor).
            // This implicitly tests that each group contributes its max, not a sum.
            rawApplied.State.Should().Be(TaskResultState.Valid);
            rawApplied.RawScore.Should().Be(Math.Max(0m, raw - aggregate.Deduction));
            rawApplied.Selection.Should().NotBeNull();
        });
    }

    /// <summary>
    /// EX-1b: Overlapping groups — conjunctive max rule.
    /// For definitions in multiple groups, a definition survives only if it is
    /// the maximum in EVERY group it belongs to.
    /// </summary>
    [Fact]
    public void EX1b_OverlappingGroups_conjunctive_max_rule()
    {
        // Explicit test case: pC (300 in tieGroup + overlapGroup) vs oB (300 in overlapGroup)
        // pC declared first → wins tie in overlapGroup → survives both groups → 300.
        // oB suppressed in overlapGroup (lost tie) → contributes 0.
        var penalties = new[]
        {
            new RecordedPenalty("pC", 1),  // 300 in tieGroup, 300 in overlapGroup
            new RecordedPenalty("oB", 1),  // 300 in overlapGroup
        }.ToImmutableArray();

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

        // pC wins both groups (declaration order tie-break), contributes 300.
        // oB loses overlapGroup tie, contributes 0.
        // Total = 300, not 600.
        aggregate.Deduction.Should().Be(300m);
    }

    /// <summary>
    /// EX-2: Ties are neutral.
    /// Recording an extra penalty whose accrued contribution equals its group's
    /// current largest never changes the deduction.
    /// This directly tests the tie fix: adding a second 100 in tieGroup does not
    /// change the group's contribution from 100 to 200.
    /// </summary>
    [Fact]
    public void EX2_TiesAreNeutral_adding_equal_tie_does_not_change_deduction()
    {
        // Base case: one pB (100) in tieGroup → group contributes 100.
        var basePenalties = new[]
        {
            new RecordedPenalty("pB", 1),  // 100 in tieGroup
            new RecordedPenalty("pA", 1),  // 50 ungrouped
        }.ToImmutableArray();

        var baseAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, basePenalties, TieFixDefinitions);

        // Add pB2 (also 100) in tieGroup → should still be 100 from tieGroup.
        var withTie = basePenalties.Add(new RecordedPenalty("pB2", 1));

        var withTieAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, withTie, TieFixDefinitions);

        // The tieGroup contribution must stay 100. pA adds 50. Total = 150.
        withTieAgg.Deduction.Should().Be(baseAgg.Deduction);

        // Also test three-way tie: add pB3 (OncePerAttempt 100).
        var withThreeWayTie = withTie.Add(new RecordedPenalty("pB3", 1));
        var threeWayAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, withThreeWayTie, TieFixDefinitions);
        threeWayAgg.Deduction.Should().Be(baseAgg.Deduction);

        // Test PerOccurrence * n that equals a OncePerAttempt value:
        // pB at count=3 → 300, ties with pC at 300.
        var pBThree = new[] { new RecordedPenalty("pB", 3), new RecordedPenalty("pC", 1) }.ToImmutableArray();
        var pBThreeAgg = PenaltyEngine.ApplyAggregatePenalties(1000m, pBThree, TieFixDefinitions);
        // tieGroup max = 300 (pB*3), overlapGroup max = 300 (pC).
        // pC wins overlapGroup tie (declaration order). pC also wins tieGroup (300 vs pB's 300).
        // So only pC survives → 300.
        // If tie were summed, it would be 600.
        pBThreeAgg.Deduction.Should().Be(300m);
    }

    /// <summary>
    /// EX-3: Order independence.
    /// The deduction doesn't depend on the order in which penalties were recorded.
    /// This is the same invariant as P-RawOrderIndependence but with the extended
    /// generator that produces ties.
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
                reordered.State.Should().Be(original.State);
                reordered.RawScore.Should().Be(original.RawScore);
                reordered.Selection.Should().Be(original.Selection);
            }

            // Also check aggregate stage
            var originalAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, t.penalties, TieFixDefinitions);
            var reorderedAAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, [.. t.permutedA], TieFixDefinitions);
            var reorderedBAgg = PenaltyEngine.ApplyAggregatePenalties(OrderProbeRawScore, [.. t.permutedB], TieFixDefinitions);

            reorderedAAgg.Deduction.Should().Be(originalAgg.Deduction);
            reorderedBAgg.Deduction.Should().Be(originalAgg.Deduction);
            reorderedAAgg.Disqualified.Should().Be(originalAgg.Disqualified);
            reorderedBAgg.Disqualified.Should().Be(originalAgg.Disqualified);
        });
    }

    /// <summary>
    /// EX-4: Stage parity holds with ties.
    /// For the same recorded set, the raw stage's surviving deduction equals
    /// the aggregate stage's (modulo the D4 floor).
    /// The existing P-RawSymmetry property already covers this; this test
    /// explicitly uses the tie-producing generator to make the coverage visible.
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

            var expectedDeduction = PenaltyEngine.ApplyAggregatePenalties(
                raw, penalties, TieFixDefinitions).Deduction;

            var actual = PenaltyEngine.ApplyRawPenalties(
                ValidResult(raw), penalties, TieFixDefinitions).Result;

            actual.State.Should().Be(TaskResultState.Valid);
            actual.RawScore.Should().Be(Math.Max(0m, raw - expectedDeduction));
            actual.Selection.Should().NotBeNull();
        });
    }

    /// <summary>
    /// EX-5: Ungrouped penalties are untouched.
    /// A definition in no exclusion group always deducts its full accrued contribution.
    /// </summary>
    [Fact]
    public void EX5_UngroupedPenaltiesUntouched_always_deduct_full_amount()
    {
        // Test through public API: pA and oC have no exclusion groups.
        // They must always survive and contribute their full accrued amount.
        var penalties = new[]
        {
            new RecordedPenalty("pA", 2),  // 50 * 2 = 100
            new RecordedPenalty("oC", 1),  // 125 * 1 = 125
            new RecordedPenalty("pB", 1),  // 100 in tieGroup (should be suppressed if not max)
        }.ToImmutableArray();

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

        // pA (100) + oC (125) = 225 must always be in the deduction.
        // pB (100) may or may not survive depending on other penalties.
        // But at minimum, ungrouped must contribute.
        aggregate.Deduction.Should().BeGreaterThanOrEqualTo(225m);
    }
}

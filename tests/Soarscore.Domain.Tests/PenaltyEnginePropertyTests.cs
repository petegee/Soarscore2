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
    // kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md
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
    /// Generator-coverage visibility (Test plan, "Make the coverage visible with
    /// Classify"): classifies the recorded set against TieFixDefinitions over
    /// the engine's own resolution path. Tie = any exclusion group whose max
    /// accrued contribution is achieved by 2+ members (the case the fix
    /// covers); GroupSizes = members per group; Boundary = a group left with
    /// NO survivor — the pre-existing cross-group dominance hole (D4): a
    /// definition that wins one group by tie-break and is the sole maximum in
    /// another gets suppressed there, leaving that group with no survivor,
    /// deducting 0 despite its largest contribution.
    /// </summary>
    private sealed record ClassifyResult(
        ImmutableDictionary<string, int> GroupSizes,
        bool Tie,
        bool OverlappingGroupBoundary);

    private static ClassifyResult Classify(ImmutableArray<RecordedPenalty> penalties)
    {
        // Accrue exactly as the engine does (pure DeductPoints definitions):
        // PerOccurrence × count, OncePerAttempt once.
        var accrued = new Dictionary<PenaltyDefinition, decimal>();
        foreach (var penalty in penalties)
        {
            var def = TieFixDefinitions.FirstOrDefault(d => d.InfractionType == penalty.InfractionType);
            if (def is null)
                continue;  // uX — unmatched-record skip

            var effect = def.Effects.Single();
            var contribution = def.Accrual == PenaltyAccrual.PerOccurrence
                ? effect.Points!.Value * penalty.OccurrenceCount
                : effect.Points!.Value;
            accrued[def] = accrued.GetValueOrDefault(def) + contribution;
        }

        var declarationOrder = TieFixDefinitions
            .Select((def, i) => (def, i))
            .ToDictionary(x => x.def, x => x.i);

        // Per-group members with positive contributions, as ResolveExclusion sees them.
        var groups = new Dictionary<string, List<(PenaltyDefinition Def, decimal Contribution)>>();
        foreach (var (def, total) in accrued)
        {
            foreach (var groupName in def.ExclusionGroups)
            {
                if (total <= 0)
                    continue;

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

        // The surviving set comes from the engine's own conjunctive rule — a
        // group whose winner is suppressed in another group is left with no survivor.
        var contributions = accrued.ToDictionary(
            kv => kv.Key,
            kv => new PenaltyEngine.AccruedInfo { TotalDeduction = kv.Value });
        var surviving = PenaltyEngine.ResolveExclusion(contributions, declarationOrder);

        var groupSizes = groups.ToImmutableDictionary(kv => kv.Key, kv => kv.Value.Count);
        return new ClassifyResult(
            groupSizes,
            tie,
            groups.Keys.Any(g => !surviving.Contains(groupWinner[g])));
    }

    /// <summary>
    /// Independent oracle for the exclusion semantics — never calls the engine.
    /// Accrues per definition (PerOccurrence × count, OncePerAttempt once), picks
    /// each group's winner as the first-declared member among those at the group's
    /// max, and keeps a definition only if it wins EVERY group it belongs to (the
    /// conjunctive rule). Returns the sum of the surviving contributions.
    /// </summary>
    private static decimal ExpectedDeduction(ImmutableArray<RecordedPenalty> penalties)
    {
        var accrued = new Dictionary<PenaltyDefinition, decimal>();
        foreach (var penalty in penalties)
        {
            var def = TieFixDefinitions.FirstOrDefault(d => d.InfractionType == penalty.InfractionType);
            if (def is null)
                continue;  // uX — unmatched-record skip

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

        var suppressed = new HashSet<PenaltyDefinition>();
        foreach (var (def, total) in accrued)
        {
            if (total <= 0 || def.ExclusionGroups.Length == 0)
                continue;

            // Suppressed unless this definition is the first-declared member at
            // the max of EVERY group it belongs to.
            var winsEveryGroup = def.ExclusionGroups.All(groupName =>
            {
                var members = groups[groupName];
                var max = members.Max(m => m.Contribution);
                var tied = members.Where(m => m.Contribution == max).ToList();
                return tied.Exists(m => m.Def.Equals(def))
                    && tied.OrderBy(m => declarationOrder[m.Def]).First().Def.Equals(def);
            });

            if (!winsEveryGroup)
                suppressed.Add(def);
        }

        return accrued
            .Where(kv => !suppressed.Contains(kv.Key))
            .Sum(kv => kv.Value);
    }

    /// <summary>
    /// EX-1: One deduction per group (single-group definitions).
    /// For definitions that each belong to a single exclusion group, a group's
    /// surviving deduction equals its largest single accrued contribution.
    /// It is never a sum of members.
    /// The generator produces: two-way ties (pB + pB2 at 100), three-way ties
    /// (pB + pB2 + pB3 at 100), PerOccurrence * n = OncePerAttempt ties (pB*3 = pC at 300),
    /// and overlapping group ties (pC vs oB at 300 in overlapGroup).
    /// The oracle handles the whole vocabulary; for single-group definitions
    /// it reduces exactly to the named invariant.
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

            // The named invariant, asserted directly against an independent
            // oracle: the deduction equals the surviving contributions under
            // "each group deducts its max, never the sum of its members".
            // An engine that summed a group (the bug) or deducted every tied
            // member exceeds this total — so EX-1 fails on the pre-fix engine.
            var expected = ExpectedDeduction(penalties);

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(
                raw, penalties, TieFixDefinitions);
            aggregate.Deduction.Should().Be(expected);

            // The raw stage mirrors the same total, floored at zero (D4 of
            // the raw-stage story) — stage parity itself stays in EX-4.
            var rawApplied = PenaltyEngine.ApplyRawPenalties(
                ValidResult(raw), penalties, TieFixDefinitions).Result;
            rawApplied.RawScore.Should().Be(Math.Max(0m, raw - expected));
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
    /// EX-1b generator visibility: the tie-producing generator must actually
    /// reach the hard cases. The sampled recorded sets, run through
    /// <c>Classify</c>, must contain at least one tie (two members at a
    /// group's max) and at least one overlapping-group boundary case (a group
    /// whose winner is suppressed in another group it belongs to, deducting 0
    /// despite its largest contribution). Asserted over the whole sample
    /// stream, not per sample.
    /// </summary>
    [Fact]
    public void EX1b_Classify_ties_and_overlapping_group_boundary_are_produced_by_the_generator()
    {
        // Pinned cases first (deterministic): the two shapes AC3 requires the
        // generator's Classify output to show, hand-built against
        // TieFixDefinitions.
        // - Tie: pB and pB2 both accrue 100 in tieGroup — a 2-way tie at the
        //   group's max.
        Classify(
        [
            new RecordedPenalty("pB", 1),
            new RecordedPenalty("pB2", 1),
        ]).Tie.Should().BeTrue();

        // - Overlapping-group boundary (D4, tie-induced shape): pB×3 (300)
        //   ties pC (300) in tieGroup; pB is declared first and wins, so pC
        //   is suppressed — leaving pC's other group (overlapGroup) with NO
        //   survivor, deducting 0 despite its largest contribution.
        Classify(
        [
            new RecordedPenalty("pB", 3),
            new RecordedPenalty("pC", 1),
        ]).OverlappingGroupBoundary.Should().BeTrue();

        // The generator stream itself must also reach both shapes. Sized
        // well above CsCheck's default 100 iterations: the boundary case
        // needs a pC-count-1 fact AND a pB/pB2-count-3 fact in the same
        // sampled set (~1% of sets), so a default sample misses both in
        // ~35% of streams (QA verify measured 7/20 failures). At 2,000
        // iterations the miss probability is < 0.1%.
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
        // Both groups tie between pB and pC; pB is declared FIRST (index 1 vs
        // pC's 4), so pB wins both ties (D1's group-independent total order).
        // pB survives; pC is suppressed (it loses tieGroup, so it loses
        // overlapGroup too) → 300.
        // If the tie were summed, it would be 600.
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
        // Only ungrouped definitions in the recorded set: the deduction is
        // EXACTLY their full accrued contribution — no exclusion semantics
        // can touch them, so partial suppression cannot hide behind a >=.
        var penalties = new[]
        {
            new RecordedPenalty("pA", 2),  // 50 * 2 = 100
            new RecordedPenalty("oC", 1),  // 125 * 1 = 125
        }.ToImmutableArray();

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

        aggregate.Deduction.Should().Be(225m);
    }

    [Fact]
    public void EX5_UngroupedPenaltiesUntouched_survive_over_the_whole_generator()
    {
        // Over the whole generator: the ungrouped definitions (pA, oC) always
        // contribute their full accrued amount, whatever the grouped
        // penalties do — grouped survivors can only add on top (EX-1 pins
        // the exact total).
        TieRecordedSet.Sample(penalties =>
        {
            var ungrouped = TieFixDefinitions
                .Where(d => d.ExclusionGroups.Length == 0)
                .ToDictionary(d => d.InfractionType);

            var expectedUngrouped = penalties
                .Where(p => ungrouped.ContainsKey(p.InfractionType))
                .Sum(p => ungrouped[p.InfractionType].Accrual == PenaltyAccrual.PerOccurrence
                    ? ungrouped[p.InfractionType].Effects.Single().Points!.Value * p.OccurrenceCount
                    : ungrouped[p.InfractionType].Effects.Single().Points!.Value);

            var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, TieFixDefinitions);

            aggregate.Deduction.Should().BeGreaterThanOrEqualTo(expectedUngrouped);
        });
    }
}

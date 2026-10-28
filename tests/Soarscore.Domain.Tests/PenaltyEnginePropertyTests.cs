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
            facts.Select(f => new RecordedPenalty(f.Type, null, f.Count)).ToImmutableArray());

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

    // ================= Boundary-suppression generator (CD-1/CD-2 visibility)
    // kanban/in-progress/rem_penalty-cross-group-dominance-under-deducts.md:
    // a vocabulary built to REACH both boundary shapes of the conjunctive rule
    // (owner decision Option A, 2026-10-28): a definition strictly dominated in
    // one of its groups is suppressed from ALL of them, so a group whose every
    // member is suppressed deducts 0. tieS/tieC/big reach the tie-induced hole
    // (equal contributions → declaration-order tie-break suppresses the
    // multi-group member); domA/domB/domZ reach the strictly-dominated hole
    // (both multi-group members lose domZ's group strictly).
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
        from type in Gen.OneOfConst("tieS", "tieC", "bigO", "domA", "domB", "domZ")
        from count in Gen.Int[0, 3]
        select (type, count);

    private static readonly Gen<ImmutableArray<RecordedPenalty>> BoundaryRecordedSet =
        BoundaryFact.Array[0, 5].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, null, f.Count)).ToImmutableArray());

    /// <summary>
    /// Test-side re-derivation of the documented suppression semantics — per
    /// scope: accrue points × occurrences per definition, choose each group's
    /// winner (max contribution, ties to the earlier declaration), keep a
    /// definition only if it wins EVERY group it belongs to, and sum the
    /// survivors' contributions. Also labels each recorded set with the
    /// boundary shapes it contains, so the generator's coverage is visible:
    /// <c>OverlappingGroupBoundary</c> (a multi-group definition is active),
    /// <c>StrictlyDominatedHole</c> (a group emptied because its winner was
    /// strictly outranked in another group) and <c>TieInducedHole</c> (a group
    /// emptied because its winner lost a declaration-order tie elsewhere).
    /// </summary>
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

    /// <summary>
    /// CD-3/CD-4/CD-5 (kanban/in-progress/rem_penalty-cross-group-dominance-
    /// under-deducts.md): the engine's deduction equals the independently
    /// re-derived conjunctive oracle on every sampled case — including the
    /// classified hole cases, where the holed group's contribution is entirely
    /// absent from the charged total.
    /// </summary>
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

    /// <summary>
    /// CD-1/CD-2 generator visibility (hand-built, deterministic — mirrors the
    /// tie-fix story's final fix for its flaky Classify label): the classifier
    /// labels both hole shapes and the plain overlap boundary on exact cases,
    /// with the engine total anchored to the hand-derived value.
    /// </summary>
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

        // Tie-induced: tieS and tieC tie at 300 in gT; declaration order gives
        // gT to tieS → tieC suppressed → gO (tieC's other group) empties → the
        // engine charges tieS's 300 only.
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
}

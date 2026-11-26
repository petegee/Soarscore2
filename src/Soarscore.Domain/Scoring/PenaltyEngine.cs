// PenaltyEngine — kanban/completed/scoring-service-plan.md WI-6; stage routing
// amended per D1: kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-1;
// raw-stage Disqualify flag per
// kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2.
// per-attempt exclusion groups per
// kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md (WI-4, WI-5).
// Declaration-order tie-break among equal contributions per D1:
// kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md.
//
// Applies penalties at both pipeline stages, with exclusion-group semantics and
// accrual. The stage follows the RECORDED SCOPE of each penalty record (D1):
// Flight/Entry-scoped records act entirely at the task-round stage (raw,
// pre-normalisation) — all their declared effects, DeductPoints included, land
// there; TaskRound/Competition-scoped records act at the final aggregate as
// before. Every declared effect now acts at its owning stage: Zero* → NoResult,
// DeductPoints → subtract, Disqualify → the RawPenaltyApplication flag carried
// to final assembly (D-B2). Exclusion-group suppression is single-pass:
// compute all accrued contributions first, suppress, then apply survivors. The
// result does not depend on evaluation order.
//
// Per-attempt semantics (WI-4, WI-5):
// - OncePerAttempt accrues once per distinct FlightSequence (null = Entry scope)
// - PerOccurrence accrues per occurrence across all FlightSequences
// - Exclusion groups are resolved independently per FlightSequence, and only
//   the surviving per-sequence contributions are charged: a definition
//   suppressed on one attempt still deducts on another where it wins.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Applies penalties at both pipeline stages. There is no appliedAt attribute
/// (design rule #6); instead the pipeline stage follows the RECORDED penalty's
/// SCOPE (D1): Flight/Entry-scoped records are owned by the task-round stage
/// (raw/pre-normalisation), TaskRound/Competition-scoped records by the final
/// aggregate — and every declared effect acts within its owning stage
/// (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2).
/// </summary>
public static class PenaltyEngine
{
    /// <summary>
    /// <para>Apply ALL effects of Flight/Entry-scoped records at the task-round stage —
    /// ZeroFlight/ZeroRound/ZeroTask, DeductPoints AND Disqualify (D1, D-B1).
    /// Called BEFORE normalisation. Returns the possibly-penalised TaskResult
    /// plus the Disqualify flag, which is flag-only (D-B2): no arithmetic
    /// change, OR-accumulated at final assembly into
    /// FinalCompetitorScore.Disqualified.</para>
    /// <para>A matched DeductPoints effect subtracts pre-normalisation, so the
    /// deducted raw feeds winner-finding directly: the group's 1000 anchors on
    /// the best deducted raw — GliderScore's late-landing placement
    /// (varFltDednIdx=1, FltPenalty inside RawScore).</para>
    /// <para>Floor (D4): a deducted HigherIsBetter raw never goes below zero — the
    /// task-round analogue of FAI General §6 / C.19 ("a score that would go
    /// negative is recorded as zero"). For LowerIsBetter tasks (F3B speed /
    /// F3F) a declared-points pre-normalisation deduction has no rule-grounded
    /// meaning in either rulebook, and no rulebook or fixture exercises it
    /// today — surface it if one ever does. TaskResult carries no direction, so
    /// the arithmetic below is direction-blind: the same subtract-and-floor
    /// applies either way.</para>
    /// <para>A Zero* effect zeroes to NoResult so the penalized competitor is
    /// excluded from winner-finding (design rule #4); the Disqualify flag
    /// survives that early-out (D-B3), so a Zero* + Disqualify definition
    /// yields NoResult AND the flag — both declared effects acted.</para>
    /// <para>The Disqualify flag does not zero: aggregate-stage Disqualify sets
    /// FinalCompetitorScore.Disqualified without arithmetic change, so
    /// entry-scoped Disqualify does not either (D-B2). Unmatched infraction
    /// types remain skipped (events-already-in-log safety net).</para>
    /// </summary>
    /// <param name="result">The task result to potentially penalise or zero.</param>
    /// <param name="penalties">Recorded penalties scoped to this Entry/TaskRound.</param>
    /// <param name="definitions">Penalty definitions from the adopted rules.</param>
    public static RawPenaltyApplication ApplyRawPenalties(
        TaskResult result,
        ImmutableArray<RecordedPenalty> penalties,
        ImmutableArray<PenaltyDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(result);

        // NoResult input stays untouched: penalties have nothing valid left to act on.
        if (result.State is not TaskResultState.Valid)
            return new RawPenaltyApplication(result, Disqualified: false);

        if (penalties.IsDefaultOrEmpty)
            return new RawPenaltyApplication(result, Disqualified: false);

        var defLookup = BuildDefinitionLookup(definitions);

        // D2: same accrual path as the aggregate stage.
        var (contributions, flightSequenceContributions) = Accrue(penalties, defLookup);

        if (contributions.Count == 0)
            return new RawPenaltyApplication(result, Disqualified: false);

        var declarationOrder = BuildDeclarationOrder(definitions);
        var surviving = ResolveExclusion(flightSequenceContributions, declarationOrder);

        // D-B3: the Disqualify accrual must be known BEFORE the Zero* scan so
        // the early-out below can carry the flag — a Zero* + Disqualify
        // definition then yields NoResult AND the flag, both declared effects
        // acted (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2).
        var anyDisqualify = contributions.Values.Any(i => i.HasDisqualify);

        // Zero-dominance (D3), checked across ALL contributed definitions,
        // suppressed or not: Zero*-carrying definitions cannot join exclusion
        // groups (adoption check), so suppression cannot touch them.
        var zeroing = contributions.Keys.SelectMany(def => def.Effects).Any(effect =>
            effect.Effect is PenaltyEffect.ZeroFlight
                          or PenaltyEffect.ZeroRound
                          or PenaltyEffect.ZeroTask);
        if (zeroing)
        {
            // Zeroed by a raw penalty → NoResult so the competitor
            // is excluded from normalisation's winner finding. The
            // Disqualify flag rides along (D-B3) — the flag does not
            // zero (D-B2).
            return new RawPenaltyApplication(ZeroTaskRound(result), anyDisqualify);
        }

        // Disqualify (D-B1/D-B2): the accrued flag (HasDisqualify, possibly
        // computed above) is now actioned as the returned flag — flag-only,
        // no score change, carried to final assembly via ScoreGroup's walk.
        // A Disqualify-carrying definition can never be suppressed out of
        // flagging: exclusion groups admit only all-DeductPoints definitions
        // (adoption check 16, D-B4).

        // Sum the surviving per-sequence contributions — a definition suppressed
        // on one attempt is not charged for it.
        var totalDeduction = flightSequenceContributions
            .Where(kv => surviving.Contains(kv.Key))
            .Sum(kv => kv.Value.TotalDeduction);

        // Subtracted pre-normalisation (feeds winner finding); floored per D4 —
        // HigherIsBetter analogue of FAI General §6 / C.19. State stays Valid,
        // Selection untouched: normalisation and reflight collapse read them.
        return new RawPenaltyApplication(
            result with { RawScore = Math.Max(0m, result.RawScore - totalDeduction) },
            anyDisqualify);
    }

    /// <summary>
    /// The task-round a Zero* effect leaves: NoResult, so normalisation's winner
    /// finding excludes the competitor. Shared by declared and discretionary zeros.
    /// </summary>
    internal static TaskResult ZeroTaskRound(TaskResult result) =>
        result with
        {
            State = TaskResultState.NoResult,
            Selection = null,
            RawScore = 0m,
        };

    /// <summary>
    /// Apply aggregate penalties (DeductPoints, Disqualify).
    /// Called AFTER drops, BEFORE ranking.
    /// TaskRound/Competition-scoped records land here (D1); entry-scoped
    /// records are handled by ApplyRawPenalties instead — the two functions
    /// receive disjoint inputs, so there is no double-count.
    /// </summary>
    /// <param name="score">The competitor's aggregate score after drops.</param>
    /// <param name="penalties">Recorded penalties scoped to Competition level.</param>
    /// <param name="definitions">Penalty definitions from the adopted rules.</param>
    public static PenaltyApplication ApplyAggregatePenalties(
        decimal score,
        ImmutableArray<RecordedPenalty> penalties,
        ImmutableArray<PenaltyDefinition> definitions)
    {
        if (penalties.IsDefaultOrEmpty)
            return new PenaltyApplication(Deduction: 0m, Disqualified: false);

        var defLookup = BuildDefinitionLookup(definitions);

        var (contributions, flightSequenceContributions) = Accrue(penalties, defLookup);

        if (contributions.Count == 0)
            return new PenaltyApplication(Deduction: 0m, Disqualified: false);

        // Exclusion-group suppression (single-pass, per flight sequence).
        var declarationOrder = BuildDeclarationOrder(definitions);
        var surviving = ResolveExclusion(flightSequenceContributions, declarationOrder);

        // Sum the surviving per-sequence contributions — a definition suppressed
        // on one attempt is not charged for it.
        var survivingApplications = flightSequenceContributions
            .Where(kv => surviving.Contains(kv.Key))
            .ToArray();
        var totalDeduction = survivingApplications.Sum(kv => kv.Value.TotalDeduction);
        var disqualified = survivingApplications.Any(kv => kv.Value.HasDisqualify);

        return new PenaltyApplication(
            Deduction: totalDeduction,
            Disqualified: disqualified
        );
    }

    /// <summary>
    /// Shared accrual for both pipeline stages (D2 — identical accrual and
    /// exclusion semantics at raw and aggregate):
    /// kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-1.
    /// <para>
    /// Matches penalties to definitions via the lookup and computes the total
    /// accrued contribution per definition, also tracking which definitions
    /// have a Disqualify effect.
    /// </para>
    /// <para>
    /// Returns two structures:
    /// 1. contributions: total accrued per definition (for Zero* scan, Disqualify flag, total deduction sum)
    /// 2. flightSequenceContributions: per (definition, FlightSequence) contributions for exclusion resolution
    /// </para>
    /// </summary>
    private static (Dictionary<PenaltyDefinition, AccruedInfo> Contributions,
                    Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual> FlightSequenceContributions)
        Accrue(
            ImmutableArray<RecordedPenalty> penalties,
            Dictionary<string, PenaltyDefinition> defLookup)
    {
        // contributions: per-definition totals (used for Zero* scan, Disqualify flag)
        var contributions = new Dictionary<PenaltyDefinition, AccruedInfo>();

        // flightSequenceContributions: per (definition, FlightSequence) for exclusion resolution
        // Key: (PenaltyDefinition, FlightSequence) — FlightSequence is null for Entry-scoped
        // Value: accrual info for that specific flight sequence
        var flightSequenceContributions = new Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual>();

        // Group penalties by (InfractionType, FlightSequence) — the same
        // coordinate GetEntryPenalties groups by, so a RecordedPenalty's
        // FlightSequence is its attempt coordinate.
        var penaltiesByTypeAndSequence = penalties
            .GroupBy(p => (p.InfractionType, p.FlightSequence))
            .ToDictionary(g => g.Key, g => g.ToImmutableArray());

        foreach (var ((infractionType, flightSequence), penaltyGroup) in penaltiesByTypeAndSequence)
        {
            if (!defLookup.TryGetValue(infractionType, out var def))
                continue;

            // Ensure definition entry exists in contributions
            if (!contributions.TryGetValue(def, out var defInfo))
            {
                defInfo = new AccruedInfo();
                contributions[def] = defInfo;
            }

            // Compute per-flight-sequence accrual
            var fsAccrual = new FlightSequenceAccrual();

            // Total occurrence count for this (infractionType, FlightSequence)
            var totalOccurrences = penaltyGroup.Sum(p => p.OccurrenceCount);

            foreach (var effect in def.Effects)
            {
                if (effect.Effect == PenaltyEffect.DeductPoints && effect.Points.HasValue)
                {
                    // OncePerAttempt: points once per distinct FlightSequence (including null
                    // for Entry-scoped — its own evaluation scope, never mixed with a flight
                    // attempt's). PerOccurrence: points × total occurrences for this
                    // (infractionType, FlightSequence) group, summed across groups.
                    var contribution = def.Accrual == PenaltyAccrual.PerOccurrence
                        ? effect.Points.Value * totalOccurrences
                        : effect.Points.Value;

                    fsAccrual.TotalDeduction += contribution;
                    defInfo.TotalDeduction += contribution;
                }
                else if (effect.Effect == PenaltyEffect.Disqualify)
                {
                    fsAccrual.HasDisqualify = true;
                    defInfo.HasDisqualify = true;
                }
            }

            // MaxDeduction cap (D1 of rem_f3f-penalty-cap-exceeds-1000.md — per
            // flight attempt): clamp this definition's per-attempt accrued total
            // to the ceiling BEFORE exclusion resolution (D3 — a per-definition
            // cap can reorder the group winner). The per-definition total
            // (defInfo) is deliberately NOT clamped: the cap bounds each
            // attempt's contribution, not the across-attempt sum, and nothing
            // consumes that value (the Zero* scan reads keys, Disqualify reads
            // HasDisqualify only).
            if (def.MaxDeduction is { } maxDeduction)
            {
                fsAccrual.TotalDeduction = Math.Min(fsAccrual.TotalDeduction, maxDeduction);
            }

            flightSequenceContributions[(def, flightSequence)] = fsAccrual;
        }

        return (contributions, flightSequenceContributions);
    }

    /// <summary>
    /// Compute which (definition, FlightSequence) contributions survive
    /// exclusion-group suppression. Single-pass, per evaluation scope: for each
    /// FlightSequence (including null for Entry-scoped — its own evaluation
    /// scope, never mixed with a flight attempt's), compute per-group winners
    /// from that scope's contributions, then a (definition, sequence) pair
    /// survives only if its definition is the group winner in EVERY exclusion
    /// group it belongs to for that sequence. A definition suppressed on one
    /// attempt still applies on another where it wins. Within one scope, ties
    /// on contribution are broken by declaration order — the earlier-declared
    /// definition wins and the rest are suppressed (D1: equal-penalties).
    /// </summary>
    /// <param name="flightSequenceContributions">Accrued per-sequence
    /// contributions keyed by (definition, flight sequence).</param>
    /// <param name="declarationOrder">Map from definition to declaration
    /// order index; lower index wins ties.</param>
    internal static HashSet<(PenaltyDefinition Def, int? FlightSequence)> ResolveExclusion(
        Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual> flightSequenceContributions,
        Dictionary<PenaltyDefinition, int> declarationOrder)
    {
        // Group contributions by FlightSequence (null = Entry-scoped evaluation scope)
        var byFlightSequence = flightSequenceContributions
            .ToLookup(kv => kv.Key.FlightSequence, kv => (kv.Key.Def, kv.Value));

        // Surviving (definition, FlightSequence) pairs — the caller sums exactly
        // these contributions, so a definition suppressed on one attempt is not
        // charged for it.
        var surviving = new HashSet<(PenaltyDefinition Def, int? FlightSequence)>();

        foreach (var scope in byFlightSequence)
        {
            var contributions = scope.ToDictionary(x => x.Def, x => x.Value);

            // Only consider definitions that are in at least one exclusion group
            // and have a non-zero contribution FOR THIS SCOPE.
            var active = contributions
                .Where(kv => kv.Key.ExclusionGroups.Length > 0 && kv.Value.TotalDeduction > 0)
                .ToList();

            if (active.Count == 0)
            {
                // No exclusion group active for this scope — every definition
                // contributing here survives.
                foreach (var def in contributions.Keys)
                {
                    surviving.Add((def, scope.Key));
                }
                continue;
            }

            // Per-group view: groupName → list of (definition, contribution) for this scope
            var groups = new Dictionary<string, List<(PenaltyDefinition Def, decimal Contribution)>>();
            foreach (var (def, info) in active)
            {
                foreach (var groupName in def.ExclusionGroups)
                {
                    if (!groups.TryGetValue(groupName, out var list))
                    {
                        groups[groupName] = list = [];
                    }
                    list.Add((def, info.TotalDeduction));
                }
            }

            // For each group, find the max contribution and choose the winner
            // among ties using declaration order (earlier-declared wins).
            // Exactly one definition survives per group — the tie-break from
            // kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md.
            var groupWinner = new Dictionary<string, PenaltyDefinition>();
            foreach (var (name, list) in groups)
            {
                var max = list.Max(x => x.Contribution);
                var winner = list
                    .Where(x => x.Contribution == max)
                    .OrderBy(x => declarationOrder.GetValueOrDefault(x.Def, int.MaxValue))
                    .First().Def;
                groupWinner[name] = winner;
            }

            // A definition survives for this scope only if, in EVERY group it
            // belongs to, it is the chosen winner for that group. Definitions
            // not in any exclusion group (or with no contribution here) survive
            // unconditionally.
            foreach (var (def, info) in contributions)
            {
                if (def.ExclusionGroups.Length == 0 || info.TotalDeduction == 0)
                {
                    surviving.Add((def, scope.Key));
                    continue;
                }

                if (def.ExclusionGroups.All(groupName => groupWinner[groupName].Equals(def)))
                {
                    surviving.Add((def, scope.Key));
                }
            }
        }

        return surviving;
    }

    // --------------------------------------------------------- private

    /// <summary>
    /// Map each penalty definition to its declaration-order index. Lower
    /// index = declared earlier; used to break ties when two definitions
    /// contribute equally in an exclusion group (D1: equal-penalties
    /// tie-break).
    /// </summary>
    private static Dictionary<PenaltyDefinition, int> BuildDeclarationOrder(
        ImmutableArray<PenaltyDefinition> definitions)
    {
        var order = new Dictionary<PenaltyDefinition, int>();
        foreach (var (i, definition) in definitions.Index())
        {
            order[definition] = i;
        }
        return order;
    }

    private static Dictionary<string, PenaltyDefinition> BuildDefinitionLookup(
        ImmutableArray<PenaltyDefinition> definitions)
    {
        var lookup = new Dictionary<string, PenaltyDefinition>();
        foreach (var def in definitions)
        {
            lookup.TryAdd(def.InfractionType, def);
        }
        return lookup;
    }

    /// <summary>Accrued information for one penalty definition (overall totals).</summary>
    internal sealed class AccruedInfo
    {
        public decimal TotalDeduction { get; set; }
        public bool HasDisqualify { get; set; }
    }

    /// <summary>Accrued information for one penalty definition on one flight sequence.</summary>
    internal sealed class FlightSequenceAccrual
    {
        public decimal TotalDeduction { get; set; }
        public bool HasDisqualify { get; set; }
    }
}

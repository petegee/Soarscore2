// A penalty's recorded scope picks its stage: Flight/Entry before normalisation, others at the aggregate.
// Exclusion groups resolve per flight sequence, accrued before suppression, so order never matters.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Applies penalties at both pipeline stages; every declared effect acts within its owning stage.
/// </summary>
public static class PenaltyEngine
{
    /// <summary>
    /// Flight/Entry-scoped effects, before normalisation. Disqualify is a flag only; Zero* gives NoResult.
    /// A deducted raw never goes below zero (C.19: a negative score is recorded as zero).
    /// </summary>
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

        // Accrued before the Zero* scan, so that a Zero* + Disqualify definition keeps the flag.
        var anyDisqualify = contributions.Values.Any(i => i.HasDisqualify);

        // Checked across all contributed definitions: Zero* ones cannot join exclusion groups.
        var zeroing = contributions.Keys.SelectMany(def => def.Effects).Any(effect =>
            effect.Effect is PenaltyEffect.ZeroFlight
                          or PenaltyEffect.ZeroRound
                          or PenaltyEffect.ZeroTask);
        if (zeroing)
        {
            // NoResult keeps a zeroed competitor out of winner finding; the Disqualify flag rides along.
            return new RawPenaltyApplication(ZeroTaskRound(result), anyDisqualify);
        }

        // Disqualify only raises the returned flag; exclusion groups admit only DeductPoints definitions,
        // so it is never suppressed. The deduction sums surviving per-sequence contributions only.
        var totalDeduction = flightSequenceContributions
            .Where(kv => surviving.Contains(kv.Key))
            .Sum(kv => kv.Value.TotalDeduction);

        // Deducted before normalisation, floored at zero (C.19). State and Selection stay for later stages.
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
    /// Apply TaskRound/Competition-scoped DeductPoints and Disqualify, after drops and before ranking.
    /// Entry-scoped records never reach here, so nothing is counted twice.
    /// </summary>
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
    /// Accrual shared by both stages: totals per definition, and per (definition, flight sequence) for
    /// exclusion resolution.
    /// </summary>
    private static (Dictionary<PenaltyDefinition, AccruedInfo> Contributions,
                    Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual> FlightSequenceContributions)
        Accrue(
            ImmutableArray<RecordedPenalty> penalties,
            Dictionary<string, PenaltyDefinition> defLookup)
    {
        // contributions: per-definition totals (used for Zero* scan, Disqualify flag)
        var contributions = new Dictionary<PenaltyDefinition, AccruedInfo>();

        // Keyed by (definition, flight sequence); the sequence is null for Entry scope.
        var flightSequenceContributions = new Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual>();

        // The flight sequence is the penalty's attempt coordinate.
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
                    // OncePerAttempt charges once per flight sequence (null is its own scope); PerOccurrence per occurrence.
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

            // MaxDeduction caps each attempt before exclusion resolution, since a cap can change a group's winner.
            // The per-definition total is deliberately not capped; nothing reads it.
            if (def.MaxDeduction is { } maxDeduction)
            {
                fsAccrual.TotalDeduction = Math.Min(fsAccrual.TotalDeduction, maxDeduction);
            }

            flightSequenceContributions[(def, flightSequence)] = fsAccrual;
        }

        return (contributions, flightSequenceContributions);
    }

    /// <summary>
    /// The (definition, sequence) pairs that win every exclusion group they belong to, resolved per
    /// sequence; the earlier-declared definition wins a tie.
    /// </summary>
    internal static HashSet<(PenaltyDefinition Def, int? FlightSequence)> ResolveExclusion(
        Dictionary<(PenaltyDefinition Def, int? FlightSequence), FlightSequenceAccrual> flightSequenceContributions,
        Dictionary<PenaltyDefinition, int> declarationOrder)
    {
        // Group contributions by FlightSequence (null = Entry-scoped evaluation scope)
        var byFlightSequence = flightSequenceContributions
            .ToLookup(kv => kv.Key.FlightSequence, kv => (kv.Key.Def, kv.Value));

        // The caller sums only these pairs, so a suppressed definition is not charged for that attempt.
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

            // Exactly one definition wins each group: the largest contribution, earlier-declared on a tie.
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

            // Survives only as winner of every group it is in; definitions in no group always survive.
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

    /// <summary>
    /// Declaration-order index per definition; the lower index wins ties in an exclusion group.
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

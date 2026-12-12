// Orchestrates the scoring pipeline from a Competition's adopted rules and its Entries' raw data.
// Static: it holds no state.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Wires the pipeline stages together and runs the competition-wide walk.
/// </summary>
public static partial class ScoringService
{
    // ---------------------------------------------------- granular methods

    /// <summary>Interpret one flight through flightValidWhen and raw score terms.</summary>
    public static InterpretedFlight InterpretFlight(
        ResolvedTask task,
        int flightSequence,
        IReadOnlyDictionary<string, MeasuredValue> resolvedMetrics,
        IReadOnlyDictionary<string, string>? instruments = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightInterpreter.Interpret(task, flightSequence, resolvedMetrics, instruments, declaredInstruments);

    /// <summary>Select flights from an Entry, apply caps, round.</summary>
    public static TaskResult SelectFlights(
        Entry? entry,
        ResolvedTask task,
        ImmutableArray<InterpretedFlight> interpretedFlights,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightSelector.SelectAndScore(entry, task, interpretedFlights, declaredInstruments);

    /// <summary>Normalise a group's task results.</summary>
    public static GroupResult NormaliseGroup(
        string groupRef,
        ImmutableDictionary<string, TaskResult> results,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        NormalisationEngine.Normalise(groupRef, results, task, declaredInstruments);

    /// <summary>Aggregate phase scores for one competitor, applying drops.</summary>
    public static PhaseScores Aggregate(
        string competitorRef,
        PhaseDefinition phase,
        ImmutableArray<RoundData> rounds,
        IReadOnlyDictionary<string, TaskRoundScore> allScores) =>
        PhaseAggregator.Aggregate(competitorRef, phase, rounds, allScores);

    /// <summary>
    /// Rank by final scores. A null <paramref name="tieBreaks"/> uses the class-agnostic ladder
    /// (Score then PreDropScore, descending), with nothing pending.
    /// </summary>
    public static CompetitionResult Rank(
        ImmutableArray<FinalCompetitorScore> scores,
        FinalRankingKind? finalRanking,
        PromotionRule? promotion,
        TieBreakContext? tieBreaks = null) =>
        RankingEngine.Rank(scores, finalRanking, promotion, tieBreaks ?? TieBreakContext.Display);

    /// <summary>
    /// Full pipeline for one group. The entries key only names the result row; penalties and zeros are
    /// looked up by competitor, which under re-flights differs from the entry key.
    /// </summary>
    public static GroupResult ScoreGroup(
        string groupRef,
        TaskDefinition task,
        ClassDefinition classDef,
        ImmutableDictionary<string, Entry> entries,
        IReadOnlyDictionary<string, MeasuredValue> parameterBindings,
        ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>? taskRoundPenalties = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default,
        ImmutableHashSet<string>? discretionaryZeros = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(classDef);
        ArgumentNullException.ThrowIfNull(entries);

        // 1. Resolve task parameters.
        var resolvedTask = ParameterResolver.ResolveTask(task, parameterBindings, classDef.Parameters);

        // 2. For each Entry: interpret flights, select, apply raw penalties.
        var taskResults = ImmutableDictionary.CreateBuilder<string, TaskResult>();

        foreach (var (competitorRef, entry) in entries)
        {
            // Routed zeros are keyed by competitor, so look up by the entry's subject, not the dictionary key.
            var routed = taskRoundPenalties is not null
                && entry.DummyLabel is null
                && taskRoundPenalties.TryGetValue(entry.CompetitorRef.ToString(), out var zeros)
                    ? zeros
                    : [];

            taskResults[competitorRef] = ScoreEntry(
                entry, resolvedTask, classDef, routed, declaredInstruments, discretionaryZeros);
        }

        var results = taskResults.ToImmutable();

        // Plausibility warnings only; no score is touched.
        var warnings = ComputeWarnings(resolvedTask, task.Code, results, groupRef);

        // 3. Normalise the group.
        var groupResult = NormalisationEngine.Normalise(
            groupRef, results, resolvedTask, declaredInstruments);

        return groupResult with { Warnings = warnings };
    }

    /// <summary>
    /// Walk every phase, round, task-round and group, aggregate with drops, apply aggregate penalties
    /// and rank. A declared instrument binds a tape to a metric competition-wide.
    /// </summary>
    public static Result<CompetitionResult> ScoreCompetition(
        Competition competition,
        IReadOnlyDictionary<EntryId, Entry> entries,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(entries);

        var running = new RunningTotals();
        var classDef = competition.AdoptedRules.Definition;

        foreach (var phase in competition.Phases)
        {
            var scored = ScorePhase(competition, classDef, phase, entries, declaredInstruments, running);
            if (scored.IsFailure)
            {
                return Result<CompetitionResult>.Failure(scored.Code!, scored.Message!, scored.Defects);
            }
        }

        // Checked after the walk, so a record that also zeroes reports the zeroing refusal.
        return FindUnanchoredDeduction(competition.Penalties, classDef) is { } unanchored
            ? Result<CompetitionResult>.Failure(unanchored.Code, unanchored.Message)
            : BuildResult(competition, classDef, running);
    }

    /// <summary>
    /// The totals and flags a competition walk accumulates across phases.
    /// </summary>
    private sealed class RunningTotals
    {
        public Dictionary<string, decimal> TotalsByCompetitor { get; } = [];

        public Dictionary<string, decimal> PreDropTotals { get; } = [];

        public Dictionary<string, decimal> BestDroppedScores { get; } = [];

        public Dictionary<string, List<RoundTotal>> RoundTotalsByCompetitor { get; } = [];

        public HashSet<string> RawDisqualified { get; } = [];
    }

    /// <summary>
    /// What the walk reads for one phase and what it builds for it.
    /// </summary>
    private sealed class PhaseWalk
    {
        public required Competition Competition { get; init; }

        public required ClassDefinition ClassDef { get; init; }

        public required Phase Phase { get; init; }

        public required IReadOnlyDictionary<EntryId, Entry> Entries { get; init; }

        public required ImmutableArray<DeclaredInstrument> DeclaredInstruments { get; init; }

        public required HashSet<string> UndroppableInfractions { get; init; }

        public Dictionary<string, List<TaskRoundScore>> ScoresByCompetitor { get; } = [];

        public HashSet<(int RoundOrdinal, int TaskOrdinal, string TaskCode)> WalkedSlots { get; } = [];

        public List<EmittedCell> EmittedCells { get; } = [];
    }

    /// <summary>
    /// One emitted score with its hosting task-round; <see cref="RoundOrdinal"/> is the round it
    /// aggregates into, which differs for a make-up.
    /// </summary>
    private sealed record EmittedCell(
        string CompetitorRef,
        int RoundOrdinal,
        string TaskCode,
        int HostingRoundOrdinal,
        int HostingTaskRoundOrdinal);

    /// <summary>
    /// One value per parameter: the last binding for exactly this round wins, else the last unscoped one,
    /// else it is absent. Without a round, only unscoped bindings apply.
    /// </summary>
    public static IReadOnlyDictionary<string, MeasuredValue> FlattenParameterBindings(
        ImmutableArray<ParameterBinding> bindings, int? phaseOrdinal = null, int? roundOrdinal = null)
    {
        var result = new Dictionary<string, MeasuredValue>();

        foreach (var group in bindings.GroupBy(b => b.ParameterName))
        {
            var roundScoped = group
                .Where(b => b.RoundOrdinal is not null && b.PhaseOrdinal == phaseOrdinal && b.RoundOrdinal == roundOrdinal)
                .ToImmutableArray();

            var chosen = roundScoped.IsEmpty
                ? group.LastOrDefault(b => b.RoundOrdinal is null)
                : roundScoped[^1];

            if (chosen is not null)
            {
                result[group.Key] = chosen.BoundValue;
            }
        }

        return result;
    }

    /// <summary>
    /// Interpret every flight of an Entry in sequence order, where declared metric absence semantics
    /// are applied before any interpretation.
    /// </summary>
    private static ImmutableArray<InterpretedFlight> InterpretAllFlights(
        Entry entry,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightMetricResolution.InterpretAllFlights(entry, task, declaredInstruments);

    /// <summary>
    /// The Entry's penalties grouped by infraction type and flight sequence (null for Entry scope),
    /// so exclusion groups resolve per attempt; one recorded penalty is one occurrence.
    /// </summary>
    private static ImmutableArray<RecordedPenalty> GetEntryPenalties(Entry entry) =>
        [.. entry.Penalties
            .Where(p => p.Scope is PenaltyScope.Flight or PenaltyScope.Entry)
            .GroupBy(p => (Infraction: DeclaredInfraction(p), p.FlightSequence))
            .Select(g => new RecordedPenalty(g.Key.Infraction, g.Key.FlightSequence, g.Count()))];

    private static HashSet<string> UndroppableInfractionsOf(PhaseDefinition phase) =>
        phase.Drops
            .Where(drop => drop.UndroppableInfractions is not null)
            .SelectMany(drop => drop.UndroppableInfractions!.Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether the entry carries a flight- or entry-scope penalty that the phase's
    /// drop policies list as undroppable.
    /// </summary>
    public static bool IsUndroppable(Entry entry, PhaseDefinition phase)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(phase);
        return HasUndroppableInfraction(entry, UndroppableInfractionsOf(phase));
    }

    // Task-round and competition scope never mark: a re-flight annuls the
    // task-round, so a marker there would outlive the attempt it came from.
    private static bool HasUndroppableInfraction(Entry entry, HashSet<string> infractions) =>
        infractions.Count > 0
        && entry.Penalties.Any(p => p.Scope is PenaltyScope.Flight or PenaltyScope.Entry
            && p.InfractionType is { } code && infractions.Contains(code));
}

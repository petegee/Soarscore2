// ScoringService — kanban/completed/scoring-service-plan.md WI-9, superseded by
// kanban/completed/scoring-steel-thread-plan.md (WI-2..WI-4).
//
// Domain service that orchestrates the scoring pipeline. It reads adopted rules
// and structure from the Competition aggregate and raw data from the Entry
// aggregate, resolves parameters and amendments, routes penalties, and wires
// all pipeline stages together.
//
// Granular methods let callers compute only what they need. ScoreGroup and
// ScoreCompetition run the full pipeline. Static, not instantiable (finding 6
// of the steel-thread plan) — it holds no state, matching every other stage
// in this namespace.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// The scoring domain service. Wires pipeline stages together, resolves
/// parameters and amendments, routes penalties, and orchestrates the
/// competition-wide walk.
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
    /// Rank competitors by final scores. Null <paramref name="tieBreaks"/> uses
    /// the class-agnostic display ladder (Score DESC, PreDropScore DESC,
    /// nothing surfaced as pending); <see cref="ScoreCompetition"/> is the
    /// caller that reads a phase's tie-break policy.
    /// </summary>
    public static CompetitionResult Rank(
        ImmutableArray<FinalCompetitorScore> scores,
        FinalRankingKind? finalRanking,
        PromotionRule? promotion,
        TieBreakContext? tieBreaks = null) =>
        RankingEngine.Rank(scores, finalRanking, promotion, tieBreaks ?? TieBreakContext.Display);

    // ---------------------------------------------------- convenience methods

    /// <summary>
    /// Full pipeline for one task-round group: interpret flights, select,
    /// apply raw penalties, normalise.
    /// </summary>
    /// <param name="groupRef">Group identifier (stringified GroupId — finding 3).</param>
    /// <param name="task">The task definition (unresolved — parameters are resolved here).</param>
    /// <param name="classDef">The class definition (for penalty definitions).</param>
    /// <param name="entries">
    /// The entries to score, keyed caller-chosen (reflight-groups.md WI-6b):
    /// the ordinary key is CompetitorRef (stringified), but under reflights the
    /// caller keys BY ENTRY (ReflightSelector.EntryKey) so one competitor's
    /// two live entries both normalise (decision 3). The dictionary key simply
    /// names the result row.
    /// </param>
    /// <param name="parameterBindings">Bound parameter values (from Competition.ParameterBindings).</param>
    /// <param name="taskRoundPenalties">
    /// Aggregate-scoped Zero* penalties routed to this task-round, keyed by
    /// competitor (stringified CompetitorRef) — from
    /// <see cref="GetTaskRoundZeroPenalties"/>. Optional: null/empty is exactly
    /// the pre-WI-1 behaviour. Merged into the entry's own penalties at step 2c
    /// (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-1,
    /// D-A1: an aggregate-scoped Zero* record zeroes the named task-round via
    /// the same raw-stage engine path an entry-scoped one takes, not a third
    /// apply function). The map is keyed by COMPETITOR, so lookup is by the
    /// entry's subject — <c>entry.CompetitorRef</c>, never the dictionary key,
    /// which under reflights is the entry key (ReflightSelector.EntryKey).
    /// </param>
    /// <param name="declaredInstruments">
    /// The competition's declared reading instruments, resolved against at
    /// lookup evaluation. Default (empty) is a competition that declared none.
    /// </param>
    /// <param name="discretionaryZeros">
    /// Competitors (stringified CompetitorRef) a discretionary ZeroRound or
    /// ZeroTask zeroes in this task-round, from <see cref="GetDiscretionaryTaskRoundZeros"/>.
    /// Optional: null/empty is no discretionary zero.
    /// </param>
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
            // The aggregate-scoped Zero* records routed to this task-round are
            // keyed by competitor; the entries dictionary may be keyed by entry
            // under reflights, so the lookup uses the entry's subject.
            var routed = taskRoundPenalties is not null
                && entry.DummyLabel is null
                && taskRoundPenalties.TryGetValue(entry.CompetitorRef.ToString(), out var zeros)
                    ? zeros
                    : [];

            taskResults[competitorRef] = ScoreEntry(
                entry, resolvedTask, classDef, routed, declaredInstruments, discretionaryZeros);
        }

        var results = taskResults.ToImmutable();

        // 2e. Warn-through plausibility flags from the pre-normalisation task
        //     results; no score field is touched, and Normalise's with-rebuilds
        //     preserve Selection so the values are identical either side.
        var warnings = ComputeWarnings(resolvedTask, task.Code, results, groupRef);

        // 3. Normalise the group.
        var groupResult = NormalisationEngine.Normalise(
            groupRef, results, resolvedTask, declaredInstruments);

        return groupResult with { Warnings = warnings };
    }

    /// <summary>
    /// Full competition result: walk every phase/round/task-round/group, score
    /// each group, aggregate per competitor with drops applied, apply aggregate
    /// penalties, and rank.
    /// </summary>
    /// <param name="competition">The competition, with its adopted rules and drawn structure.</param>
    /// <param name="entries">Every Entry in the competition, keyed by EntryId (EntryCollector's job to assemble).</param>
    /// <param name="declaredInstruments">
    /// The competition's declared set (tape-points-landing-seeds.md WI-3),
    /// shared across the walk's groups — a declaration binds a tape to a named
    /// metric competition-wide (owner decision 3). Default (empty) declares
    /// nothing. Callers holding the Competition pass
    /// <c>competition.DeclaredInstruments?.Instruments ?? []</c>.
    /// </param>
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
    /// The running totals a competition walk accumulates across phases: per-
    /// competitor totals, pre-drop totals, best dropped cell, per-round running
    /// totals, and the raw-stage Disqualify flags.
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
    /// The per-phase scoring context: what the walk reads (the competition, class
    /// definition, phase, entries, declared instruments) and what it builds for
    /// one phase (the per-competitor scores, the walked slot universe, every
    /// emitted cell, and the phase's undroppable infractions).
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

    // ---------------------------------------------------- D7 bookkeeping

    /// <summary>
    /// One TaskRoundScore emitted by the walk, with the task-round that hosted
    /// it — D7's raw material. <see cref="RoundOrdinal"/> is the round the cell
    /// aggregates into (the entry's counts-for round, or the hosting round when
    /// null); a cell whose RoundOrdinal differs from its hosting round is the
    /// destination-keyed make-up cell the checks below resolve.
    /// </summary>
    private sealed record EmittedCell(
        string CompetitorRef,
        int RoundOrdinal,
        string TaskCode,
        int HostingRoundOrdinal,
        int HostingTaskRoundOrdinal);

    // ---------------------------------------------------- parameter bindings

    /// <summary>
    /// Flattens Competition.ParameterBindings to one value per parameter name,
    /// the one place every caller (Competition.DrawPhase, Competition.OpenEntry,
    /// Application.Entries.TaskResolver, Application.Queries.Scoring.ScoreTaskRound,
    /// ScoreCompetition below) does it. Resolution order — Appendix A of
    /// kanban/completed/catalogue-choice-draws-plan.md, discharged by
    /// kanban/completed/per-round-parameter-bindings-plan.md: for the queried
    /// (phaseOrdinal, roundOrdinal), the last binding scoped to exactly that
    /// round wins; failing that, the last unscoped binding; failing that, the
    /// parameter is simply absent from the result (ParameterResolver falls back
    /// to the declared default, or throws). Omitting both arguments — every
    /// caller that cannot yet know a round, i.e. DrawPhase building rounds that
    /// do not exist yet — degrades to "unscoped bindings only", exactly today's
    /// behaviour, since a round-scoped binding never matches a null round.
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

    // ---------------------------------------------------- amendment resolution

    /// <summary>
    /// Resolve the effective measurements for every Flight in an Entry, in
    /// sequence order, and interpret each through the task's raw score terms.
    /// Delegates to <see cref="FlightMetricResolution.InterpretAllFlights"/>
    /// (kanban/completed/metric-absence-semantics.md WI-1): this is the
    /// single measurement-resolution point, where the task's declared absence
    /// semantics (assumed values, pending flights) are applied before any
    /// interpretation.
    /// </summary>
    private static ImmutableArray<InterpretedFlight> InterpretAllFlights(
        Entry entry,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightMetricResolution.InterpretAllFlights(entry, task, declaredInstruments);

    // ---------------------------------------------------- penalty routing

    /// <summary>
    /// Extract Flight/Entry-scoped penalties from an Entry, grouped by
    /// infraction type and flight sequence (for Flight scope) — one recorded
    /// Penalty is one occurrence (finding 4). Flight-scoped penalties are
    /// grouped per flight attempt; Entry-scoped penalties (null FlightSequence)
    /// form their own group. This implements per-attempt exclusion-group
    /// semantics (kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md).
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

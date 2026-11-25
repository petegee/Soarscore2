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

        return BuildResult(competition, classDef, running);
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

    /// <summary>
    /// The per-competitor map of aggregate-scoped Zero* penalties that anchor to
    /// one task-round (WI-1, D-A2) — the routing input <see cref="ScoreGroup"/>
    /// merges at its raw stage. A record qualifies when:
    /// <list type="bullet">
    /// <item>its recorded scope is TaskRound or Competition (aggregate scope),</item>
    /// <item>the class definition matching its infraction type (first match
    /// wins, mirroring PenaltyEngine.BuildDefinitionLookup) carries at least one
    /// ZeroFlight/ZeroRound/ZeroTask effect — keyed off <c>PenaltyEffect</c>
    /// values generically, never on a class (NFR-1),</item>
    /// <item>its <see cref="Penalty.TaskRound"/> coordinate equals
    /// <paramref name="coordinate"/> component-wise — the task-round the record
    /// names is the one that zeroes (D-A2), and</item>
    /// <item>it names a subject (<c>CompetitorRef</c>, same filter as
    /// GetAggregatePenalties — one competitor's penalty never hits the field).</item>
    /// </list>
    /// A Zero*-carrying record with a NULL coordinate cannot be anchored to any
    /// task-round: refused loudly here (D-A3 read-side safety net for events
    /// already in the log — the write side now rejects them at
    /// <c>Competition.RecordPenalty</c>), never skipped.
    /// One record is one occurrence; occurrences are grouped per competitor and
    /// infraction type, the same shape GetEntryPenalties produces.
    /// GetAggregatePenalties/ApplyAggregatePenalties are unchanged: the
    /// aggregate stage ignores Zero* effects, so no effect acts twice (D-A4).
    /// </summary>
    public static Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>> GetTaskRoundZeroPenalties(
        ImmutableArray<Penalty> competitionPenalties,
        ClassDefinition classDef,
        TaskRoundCoordinate coordinate)
    {
        ArgumentNullException.ThrowIfNull(classDef);

        // First-match-wins, same lookup discipline PenaltyEngine builds for both
        // of its stages.
        var defLookup = new Dictionary<string, PenaltyDefinition>();
        foreach (var def in classDef.Penalties)
        {
            defLookup.TryAdd(def.InfractionType, def);
        }

        static bool CarriesZeroEffect(PenaltyDefinition def) =>
            def.Effects.Any(e => e.Effect is PenaltyEffect.ZeroFlight
                                            or PenaltyEffect.ZeroRound
                                            or PenaltyEffect.ZeroTask);

        // Read-side safety net (D-A3): a Zero*-carrying aggregate record with no
        // coordinate would silently zero nothing if skipped — refuse instead.
        foreach (var p in competitionPenalties.Where(p =>
                     p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition))
        {
            if (p.InfractionType is { } infraction
                && defLookup.TryGetValue(infraction, out var def)
                && CarriesZeroEffect(def)
                && p.TaskRound is null)
            {
                return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Failure(
                    "score.zeroEffectUnanchored",
                    $"Penalty '{p.InfractionType}' against competitor "
                    + $"{p.CompetitorRef!.Value} (scope {p.Scope}) carries a zeroing effect but names no "
                    + "task-round — a zeroing rule always names the round it zeroes, so the record "
                    + "cannot be anchored and scoring refuses rather than zero nothing.");
            }
        }

        var map = competitionPenalties
            .Where(p => p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition
                && p.InfractionType is { } infraction
                && defLookup.TryGetValue(infraction, out var def) && CarriesZeroEffect(def)
                && p.TaskRound == coordinate
                && p.CompetitorRef is not null)
            .GroupBy(p => p.CompetitorRef!.Value.ToString())
            .ToImmutableDictionary(
                g => g.Key,
                g => g.GroupBy(p => DeclaredInfraction(p))
                    .Select(t => new RecordedPenalty(t.Key, null, t.Count())) // Aggregate-scoped penalties have no FlightSequence
                    .ToImmutableArray());

        return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Success(map);
    }

    /// <summary>
    /// Extract TaskRound/Competition-scoped penalties from the Competition
    /// aggregate, grouped by infraction type and counted — filtered to the one
    /// <paramref name="competitorRef"/> that is their subject. Since the Penalty
    /// payload gained a <c>CompetitorRef</c>
    /// (kanban/completed/annul-and-penalise-the-second-entry-thread.md), an
    /// aggregate penalty applies to its subject alone, never uniformly to the
    /// whole field.
    /// </summary>
    private static ImmutableArray<RecordedPenalty> GetAggregatePenalties(
        ImmutableArray<Penalty> competitionPenalties, string competitorRef) =>
        [.. competitionPenalties
            .Where(p => p.Discretionary is null
                        && p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition
                        && p.CompetitorRef is { } subject && subject.ToString() == competitorRef)
            .GroupBy(p => DeclaredInfraction(p))
            .Select(g => new RecordedPenalty(g.Key, null, g.Count()))]; // Aggregate-scoped penalties have no FlightSequence

    /// <summary>
    /// The competitors a discretionary ZeroRound or ZeroTask zeroes in one
    /// task-round. Like a declared Zero*, it acts there only, before normalisation.
    /// </summary>
    public static ImmutableHashSet<string> GetDiscretionaryTaskRoundZeros(
        ImmutableArray<Penalty> competitionPenalties,
        TaskRoundCoordinate coordinate) =>
        [.. competitionPenalties
            .Where(p => p.Discretionary is { Effect: PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask }
                        && p.TaskRound == coordinate)
            .Select(p => p.CompetitorRef)
            .OfType<CompetitorId>()
            .Select(c => c.ToString())];

    /// <summary>
    /// The competitor's discretionary points deduction and disqualification at the
    /// final aggregate: taken from the normalised total after the drop, on every
    /// task (C.19.1; general rule §6). The class floor, where it has one, applies
    /// afterwards. Each record counts once: nothing is grouped or excluded.
    /// </summary>
    private static (decimal Deduction, bool Disqualified) GetDiscretionaryAggregate(
        ImmutableArray<Penalty> competitionPenalties, string competitorRef)
    {
        var effects = competitionPenalties
            .Where(p => p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition)
            .Where(p => p.CompetitorRef is { } subject && subject.ToString() == competitorRef)
            .Select(p => p.Discretionary)
            .OfType<PenaltyEffectSpec>()
            .ToList();

        var deduction = effects
            .Where(e => e.Effect == PenaltyEffect.DeductPoints)
            .Sum(e => e.Points ?? 0m);
        return (deduction, effects.Exists(e => e.Effect == PenaltyEffect.Disqualify));
    }

    // A declared penalty always names its class infraction. Competition and Entry
    // refuse a declared penalty without one, so only discretionary records lack it.
    private static string DeclaredInfraction(Penalty penalty) =>
        penalty.InfractionType ?? throw new InvalidOperationException("A declared penalty names its infraction type.");
}

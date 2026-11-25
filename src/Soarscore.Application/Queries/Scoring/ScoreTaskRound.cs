// ScoreTaskRound — kanban/completed/scoring-steel-thread-plan.md WI-7, slice 1.
//
// Scores one task-round's groups: what gets read out at the field when a
// group lands. GroupRef optional — unset scores every group in the task-round.
//
// CompetitionLoader.LoadAsync -> EntryCollector.CollectAsync ->
// ScoringService.ScoreGroup per group -> map the engine's string refs
// (finding 3) back to typed ids for the view, so no bare string crosses the
// Api boundary where the rest of the API uses ids.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Scoring;

/// <summary>One competitor's result within a scored group. A competitor with two
/// live entries in one group (the reflight shape) appears twice — once per
/// Entry — distinguished by <see cref="Role"/>. Collapse to one score per
/// task-round is the aggregate's job (ScoreCompetition), not this per-group
/// view's (reflight-groups.md WI-7).</summary>
/// <param name="RawScore">The post-normalisation score — unchanged semantics
/// (pre-normalisation-score-view-field.md trap 5).</param>
/// <param name="PreNormalisationScore">The engine's unnormalised (pre-normalisation)
/// score for this row — the value <see cref="RawScore"/> held entering
/// Normalise, preserved through the overwrite
/// (kanban/completed/pre-normalisation-score-view-field.md#WI-2).</param>
/// <param name="AwaitingCapture">The row's pending flights' awaited-metric
/// diagnostics, carried on the engine's TaskResult and surfaced here rather
/// than re-derived (kanban/completed/metric-absence-semantics.md#WI-3) — so
/// the field readout distinguishes "awaiting capture" from a genuine
/// no-result. Diagnostics are per TaskResult and rows are per Entry, so a
/// competitor with two live entries sees each entry's on its own row.</param>
public sealed record CompetitorTaskResultView(
    CompetitorId CompetitorRef,
    ReflightRole Role,
    TaskResultState State,
    decimal RawScore,
    decimal PreNormalisationScore,
    ImmutableArray<PendingFlightDiagnostic> AwaitingCapture,
    // The selected flights' term breakdowns, verbatim from
    // <c>TaskResult.Selection</c>: each flight carries its pre-normalisation
    // terms and its post-normalisation terms. Empty (never null) for
    // <c>NoResult</c> rows — absence, never zero.
    ImmutableArray<FlightScoreView> Flights,
    // The row's plausibility warnings, verbatim from the engine's
    // per-entry warnings (kanban/completed/turn-around-window-score-validation.md#WI-2).
    // Empty (never null) for clean rows; NoResult rows carry empty. Scores are
    // never altered by warnings — warn-through only.
    ImmutableArray<ScoreWarningView> Warnings,
    string? Label = null,
    bool ReferenceOnly = false);

/// <summary>One score term's awarded contribution on one flight, projected
/// verbatim from the engine's own <see cref="TermContribution"/>. Serves
/// either term list: a <see cref="FlightScoreView.Terms"/> entry awards a raw
/// <c>Score</c> term, a <see cref="FlightScoreView.NormalisedTerms"/> entry a
/// post-normalisation <c>ScoreNormalised</c> term. Key by
/// <see cref="MetricRef"/>, not position: term order is an engine detail
/// (NdcScore law 3).</summary>
/// <param name="TermIndex">Position in the term list this entry belongs to —
/// <c>Score</c> or <c>ScoreNormalised</c> — the same index the engine keys
/// contributions by.</param>
/// <param name="MetricRef">The metric the term consumes, unwrapped through
/// conditionals per <see cref="ScoreTermRefs.GetTermMetricRef"/> — null for
/// <c>ConstantTerm</c>, which consumes none.</param>
/// <param name="MetricConsumed">Verbatim contribution input (always the
/// uncapped raw value).</param>
/// <param name="Points">Verbatim contribution award — no rounding, no
/// formatting, no normalisation math.</param>
public sealed record ScoreTermView(
    int TermIndex,
    string? MetricRef,
    decimal MetricConsumed,
    decimal Points);

/// <summary>One selected flight's term breakdowns, in that entry's selection.
/// <see cref="Terms"/> carries the pre-normalisation <c>Score</c> terms;
/// <see cref="NormalisedTerms"/> carries the post-normalisation
/// <c>ScoreNormalised</c> terms. Per-flight <see cref="ScoreTermView.Points"/>
/// sum to the flight's score <b>before</b> PerTask-cap correction and
/// <c>RawScore</c> rounding — the deltas stay server-side, so the column never
/// re-derives <c>RawScore</c> by addition. The normalised points are added
/// after normalising, then the total is re-rounded and floored at zero, so
/// they need not sum to the delta in <c>RawScore</c>. Flight-gate-zeroed
/// flights carry the interpreter's own zeroing (empty pre-normalisation
/// terms); pending flights are omitted (their signal stays on
/// <c>AwaitingCapture</c>).</summary>
/// <param name="Sequence">The flight's 1-based sequence number (the
/// <c>flight.sequence</c> intrinsic), not the selection rank.</param>
public sealed record FlightScoreView(
    int Sequence,
    ImmutableArray<ScoreTermView> Terms,
    // The flight's post-normalisation contributions, positionally aligned with
    // the resolved task's <see cref="ResolvedTask.ScoreNormalised"/> list and
    // surfaced beside the pre-normalisation terms. Empty when the engine
    // evaluated none (never null). Not a sum: the row's RawScore is re-rounded
    // and floored at zero after these are added.
    ImmutableArray<ScoreTermView> NormalisedTerms);

/// <summary>One engine score warning, projected verbatim for the field readout
/// (kanban/completed/turn-around-window-score-validation.md WI-2): NdcScore
/// renders code + message as-is — no arithmetic, no thresholds client-side.
/// </summary>
/// <param name="Code">Stable warning code (<c>score.windowSumExceeded</c>,
/// <c>score.turnaroundCapExceeded</c>).</param>
/// <param name="Message">Human sentence naming group, competitor/entry, summed
/// seconds, and thresholds at recorded precision.</param>
public sealed record ScoreWarningView(string Code, string Message);

/// <summary>One group's scored result — the GET /task-round-result response shape.</summary>
public sealed record GroupScoreView(
    GroupId GroupRef,
    ImmutableArray<CompetitorTaskResultView> Results,
    CompetitorId? WinnerRef,
    int ValidCount,
    bool IsAnnulled,
    bool AwaitingDummy = false);

public readonly record struct ScoreTaskRound(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId? GroupRef) : IQuery<IReadOnlyList<GroupScoreView>>;

public sealed partial class ScoreTaskRoundHandler(IEventStore eventStore, IEntryQuery entryQuery)
    : IQueryHandler<ScoreTaskRound, IReadOnlyList<GroupScoreView>>
{
    public async Task<Result<IReadOnlyList<GroupScoreView>>> HandleAsync(
        ScoreTaskRound query, CancellationToken cancellationToken)
    {
        var competitionLoaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (competitionLoaded.IsFailure)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                competitionLoaded.Code!, competitionLoaded.Message!, competitionLoaded.Defects);
        }

        var competition = competitionLoaded.Value.Competition;

        var phase = competition.Phases.FirstOrDefault(p => p.Ordinal == query.PhaseOrdinal);
        if (phase is null)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                "scoreTaskRound.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No phase with ordinal {query.PhaseOrdinal}."));
        }

        var round = phase.Rounds.FirstOrDefault(r => r.Ordinal == query.RoundOrdinal);
        if (round is null)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                "scoreTaskRound.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {query.RoundOrdinal} in phase {query.PhaseOrdinal}."));
        }

        var taskRound = round.TaskRounds.FirstOrDefault(tr => tr.Ordinal == query.TaskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                "scoreTaskRound.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No task-round with ordinal {query.TaskRoundOrdinal} in round {query.RoundOrdinal}."));
        }

        var groups = taskRound.Groups;
        if (query.GroupRef is { } groupRef)
        {
            groups = [.. groups.Where(g => g.Id == groupRef)];
            if (groups.IsEmpty)
            {
                return Result<IReadOnlyList<GroupScoreView>>.Failure(
                    "scoreTaskRound.groupNotFound", $"No group with id {groupRef} in this task-round.");
            }
        }

        var taskDefinition = competition.AdoptedRules.Definition.Phases
            .SelectMany(p => p.Tasks)
            .FirstOrDefault(t => t.Code == taskRound.TaskRef);

        if (taskDefinition is null)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                "scoreTaskRound.taskNotDeclared",
                $"Task-round references task '{taskRound.TaskRef}', which is not declared by the adopted class definition.");
        }

        var entriesLoaded = await EntryCollector.CollectAsync(eventStore, entryQuery, query.CompetitionRef, cancellationToken);
        if (entriesLoaded.IsFailure)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                entriesLoaded.Code!, entriesLoaded.Message!, entriesLoaded.Defects);
        }

        var classDef = competition.AdoptedRules.Definition;
        var bindings = ScoringService.FlattenParameterBindings(competition.ParameterBindings, query.PhaseOrdinal, query.RoundOrdinal);

        var coordinate = new TaskRoundCoordinate(query.PhaseOrdinal, query.RoundOrdinal, query.TaskRoundOrdinal);
        var zeroPenalties = ResolveZeroPenalties(competition, classDef, coordinate);
        if (zeroPenalties.IsFailure)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                zeroPenalties.Code!, zeroPenalties.Message!, zeroPenalties.Defects);
        }

        var terms = ResolveScoringTerms(classDef, taskDefinition, bindings);
        if (terms.IsFailure)
        {
            return Result<IReadOnlyList<GroupScoreView>>.Failure(
                terms.Code!, terms.Message!, terms.Defects);
        }

        var context = new TaskRoundScoringContext
        {
            Query = query,
            Groups = groups,
            Entries = entriesLoaded.Value,
            ClassDef = classDef,
            TaskDefinition = taskDefinition,
            Bindings = bindings,
            ZeroPenalties = zeroPenalties.Value.Penalties,
            DiscretionaryZeros = zeroPenalties.Value.DiscretionaryZeros,
            DeclaredInstruments = competition.DeclaredInstruments?.Instruments ?? [],
            ScoreTerms = terms.Value.Score,
            NormalisedTerms = terms.Value.Normalised,
        };

        return Result<IReadOnlyList<GroupScoreView>>.Success(ScoreGroups(context));
    }

    private readonly record struct ZeroPenaltyRouting(
        ImmutableDictionary<string, ImmutableArray<RecordedPenalty>> Penalties,
        ImmutableHashSet<string> DiscretionaryZeros);

    private readonly record struct ResolvedTermLists(
        ImmutableArray<ScoreTerm> Score,
        ImmutableArray<ScoreTerm> Normalised);

    /// <summary>What the group-scoring loop reads and writes for one task-round.</summary>
    private sealed class TaskRoundScoringContext
    {
        public required ScoreTaskRound Query { get; init; }

        public required ImmutableArray<Group> Groups { get; init; }

        public required IReadOnlyDictionary<EntryId, Entry> Entries { get; init; }

        public required ClassDefinition ClassDef { get; init; }

        public required TaskDefinition TaskDefinition { get; init; }

        public required IReadOnlyDictionary<string, MeasuredValue> Bindings { get; init; }

        public required ImmutableDictionary<string, ImmutableArray<RecordedPenalty>> ZeroPenalties { get; init; }

        public required ImmutableHashSet<string> DiscretionaryZeros { get; init; }

        public required ImmutableArray<DeclaredInstrument> DeclaredInstruments { get; init; }

        public required ImmutableArray<ScoreTerm> ScoreTerms { get; init; }

        public required ImmutableArray<ScoreTerm> NormalisedTerms { get; init; }
    }

    private static GroupScoreView MapGroupResult(
        Group group,
        GroupResult result,
        ImmutableDictionary<string, Entry> entriesByKey,
        ImmutableArray<ScoreTerm> scoreTerms,
        ImmutableArray<ScoreTerm> normalisedTerms)
    {
        // The engine's uninitialised AwaitingCapture (a default ImmutableArray —
        // TaskResult's own doc) must cross the Api boundary as a real empty
        // array, or response serialisation dies mid-stream on exactly those
        // rows: on this runtime even IsEmpty throws on a default instance, so
        // the guard is IsDefaultOrEmpty (found by the Gliderscore parity
        // harness, metric-absence-semantics.md#WI-3).
        static ImmutableArray<PendingFlightDiagnostic> BoundaryEmpty(
            ImmutableArray<PendingFlightDiagnostic> awaiting) =>
            awaiting.IsDefaultOrEmpty ? [] : awaiting;

        var results = result.Results
            .Select(kv => new CompetitorTaskResultView(
                // A dummy row names no pilot: the flyer is on the draw sheet and in the event log only.
                entriesByKey[kv.Key].DummyLabel is null ? entriesByKey[kv.Key].CompetitorRef : default,
                entriesByKey[kv.Key].Role,
                kv.Value.State,
                kv.Value.RawScore,
                result.PreNormalisationScores[kv.Key],
                BoundaryEmpty(kv.Value.AwaitingCapture),
                ProjectFlights(
                    kv.Value.Selection, scoreTerms, normalisedTerms,
                    result.NormalisedTermScores[kv.Key]),
                ProjectWarnings(result.Warnings, kv.Key),
                entriesByKey[kv.Key].DummyLabel,
                entriesByKey[kv.Key].DummyLabel is not null))
            .ToImmutableArray();

        var dummiesScored = result.Results
            .Where(kv => kv.Value.State == TaskResultState.Valid)
            .Select(kv => entriesByKey[kv.Key].DummyLabel)
            .Where(label => label is not null)
            .Distinct()
            .Count();

        return new GroupScoreView(
            GroupRef: group.Id,
            Results: results,
            WinnerRef: result.WinnerRef is { } winner
                && entriesByKey.TryGetValue(winner, out var winnerEntry)
                && winnerEntry.DummyLabel is null
                    ? winnerEntry.CompetitorRef
                    : null,
            ValidCount: result.ValidCount,
            IsAnnulled: result.IsAnnulled,
            AwaitingDummy: dummiesScored < group.Dummies.Length);
    }

    /// <summary>
    /// WI-2 (turn-around-window-score-validation.md): per-row warning projection
    /// from the engine's <c>GroupResult.Warnings</c> (WI-1). Verbatim — no
    /// formatting, no threshold math. A missing key yields empty (never
    /// throws); a null map yields empty; a default array value is normalised
    /// to a real empty so serialisation stays safe (the AwaitingCapture
    /// precedent above). NoResult rows carry empty — the engine never warns
    /// them, and absence here is never a warning.
    /// </summary>
    internal static ImmutableArray<ScoreWarningView> ProjectWarnings(
        IReadOnlyDictionary<string, ImmutableArray<ScoreWarning>>? warningsByKey,
        string key)
    {
        if (warningsByKey is null || !warningsByKey.TryGetValue(key, out var warnings) || warnings.IsDefaultOrEmpty)
            return [];
        return [.. warnings.Select(w => new ScoreWarningView(w.Code, w.Message))];
    }

    /// <summary>
    /// Project <c>TaskResult.Selection</c> through the resolved term lists.
    /// Values cross verbatim (decimal as-is — no rounding, no formatting, no
    /// normalisation math). NoResult (<c>Selection: null</c>) yields an empty
    /// array, never null; pending flights never enter <c>Selection</c> so they
    /// are omitted by construction. Flight-gate-zeroed flights carry the
    /// interpreter's own zeroing (empty contributions → empty terms).
    /// </summary>
    private static ImmutableArray<FlightScoreView> ProjectFlights(
        SelectedFlights? selection,
        ImmutableArray<ScoreTerm> scoreTerms,
        ImmutableArray<ScoreTerm> normalisedTerms,
        ImmutableArray<ImmutableArray<TermContribution>> rowNormalisedTerms)
    {
        if (selection is null)
            return [];

        var builder = ImmutableArray.CreateBuilder<FlightScoreView>(selection.Flights.Length);
        for (var i = 0; i < selection.Flights.Length; i++)
        {
            var flight = selection.Flights[i];
            // A non-empty carrier holds exactly one entry per selected flight,
            // so index directly and fail loudly on a divergence; only the
            // whole-array-absent case (a task with no ScoreNormalised terms) is
            // legitimately empty while flights exist.
            var normalised = rowNormalisedTerms.IsDefaultOrEmpty
                ? ImmutableArray<TermContribution>.Empty
                : rowNormalisedTerms[i];
            builder.Add(new FlightScoreView(
                ReadSequence(flight, i),
                ProjectTerms(flight, scoreTerms),
                ProjectNormalisedTerms(normalised, normalisedTerms)));
        }
        return builder.ToImmutable();
    }

    private static ImmutableArray<ScoreTermView> ProjectTerms(
        InterpretedFlight flight,
        ImmutableArray<ScoreTerm> scoreTerms)
    {
        if (flight.TermContributions.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<ScoreTermView>(flight.TermContributions.Count);
        foreach (var (termIndex, contribution) in flight.TermContributions)
        {
            var metricRef = termIndex >= 0 && termIndex < scoreTerms.Length
                ? ScoreTermRefs.GetTermMetricRef(scoreTerms[termIndex])
                : null;
            builder.Add(new ScoreTermView(
                termIndex, metricRef, contribution.MetricConsumed, contribution.Points));
        }
        return builder.ToImmutable();
    }

    /// <summary>
    /// Project one flight's post-normalisation contributions, positionally
    /// aligned with the resolved <c>ScoreNormalised</c> list: index <c>i</c>
    /// is the <c>ScoreNormalised[i]</c> term the engine evaluated, so the
    /// surfaced <c>MetricRef</c> comes from that term and <c>TermIndex</c>
    /// is <c>i</c>. Values cross verbatim. Empty when the engine evaluated
    /// none.
    /// </summary>
    private static ImmutableArray<ScoreTermView> ProjectNormalisedTerms(
        ImmutableArray<TermContribution> contributions,
        ImmutableArray<ScoreTerm> normalisedTerms)
    {
        if (contributions.IsDefaultOrEmpty)
            return [];

        var builder = ImmutableArray.CreateBuilder<ScoreTermView>(contributions.Length);
        for (var termIndex = 0; termIndex < contributions.Length; termIndex++)
        {
            var metricRef = termIndex < normalisedTerms.Length
                ? ScoreTermRefs.GetTermMetricRef(normalisedTerms[termIndex])
                : null;
            var contribution = contributions[termIndex];
            builder.Add(new ScoreTermView(
                termIndex, metricRef, contribution.MetricConsumed, contribution.Points));
        }
        return builder.ToImmutable();
    }

    /// <summary>
    /// The flight's 1-based sequence from its own <c>flight.sequence</c>
    /// intrinsic — never the selection rank (BestNFlights re-ranks). Falls
    /// back to position when the intrinsic is absent, which is unreachable
    /// through the interpreter (it always injects it).
    /// </summary>
    private static int ReadSequence(InterpretedFlight flight, int position)
    {
        if (flight.Metrics.TryGetValue("flight.sequence", out var seq)
            && seq.Kind == MeasuredKind.Number
            && seq.Number.HasValue)
        {
            return (int)seq.Number.Value;
        }

        return position + 1;
    }
}

// Scores one task-round's groups (every group when GroupRef is unset), mapping the engine's
// string refs back to typed ids so no bare string crosses the Api boundary.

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

/// <summary>One result per Entry, so after a reflight a competitor may appear twice, told apart by
/// <see cref="Role"/>. RawScore is post-normalisation; PreNormalisationScore is its value before.</summary>
public sealed record CompetitorTaskResultView(
    CompetitorId CompetitorRef,
    ReflightRole Role,
    TaskResultState State,
    decimal RawScore,
    decimal PreNormalisationScore,
    ImmutableArray<PendingFlightDiagnostic> AwaitingCapture,
    /// <summary>Selected flights' term breakdowns. Empty (never null) for <c>NoResult</c> rows:
    /// absence, never zero.</summary>
    ImmutableArray<FlightScoreView> Flights,
    // Plausibility warnings from the engine; they never alter a score. Empty (never null) when clean.
    ImmutableArray<ScoreWarningView> Warnings,
    string? Label = null,
    bool ReferenceOnly = false);

/// <summary>One term's contribution on one flight, verbatim from <see cref="TermContribution"/>.
/// Key by <see cref="MetricRef"/> (null for a constant term), not position.</summary>
public sealed record ScoreTermView(
    int TermIndex,
    string? MetricRef,
    decimal MetricConsumed,
    decimal Points);

/// <summary>One selected flight's terms; <see cref="Sequence"/> is 1-based flight order, not selection rank.
/// Points need not sum to <c>RawScore</c>, which is capped, rounded and floored afterwards.</summary>
public sealed record FlightScoreView(
    int Sequence,
    ImmutableArray<ScoreTermView> Terms,
    // Aligned by position with ResolvedTask.ScoreNormalised; empty, never null, when none.
    // Not a sum: RawScore is re-rounded and floored at zero after these are added.
    ImmutableArray<ScoreTermView> NormalisedTerms);

/// <summary>One engine warning: a stable <see cref="Code"/> and a human sentence, rendered
/// as-is with no client-side arithmetic or thresholds.</summary>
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

        var taskDefinition = competition.AdoptedRules.Definition.FindTask(taskRound.TaskRef);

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
        // A default ImmutableArray must cross the Api boundary as a real empty one, or serialisation
        // dies mid-stream. Test IsDefaultOrEmpty: IsEmpty throws on a default instance.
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

    /// <summary>Per-row warnings, verbatim. A missing key, null map or default array yields a
    /// real empty array so serialisation stays safe.</summary>
    internal static ImmutableArray<ScoreWarningView> ProjectWarnings(
        IReadOnlyDictionary<string, ImmutableArray<ScoreWarning>>? warningsByKey,
        string key)
    {
        if (warningsByKey is null || !warningsByKey.TryGetValue(key, out var warnings) || warnings.IsDefaultOrEmpty)
            return [];
        return [.. warnings.Select(w => new ScoreWarningView(w.Code, w.Message))];
    }

    /// <summary>Projects the selection through the resolved term lists, values verbatim.
    /// A null selection (<c>NoResult</c>) yields an empty array, never null.</summary>
    private static ImmutableArray<FlightScoreView> ProjectFlights(
        SelectedFlights? selection,
        ImmutableArray<ScoreTerm> scoreTerms,
        ImmutableArray<ScoreTerm> normalisedTerms,
        ImmutableArray<ImmutableArray<TermContribution>> rowNormalisedTerms)
    {
        if (selection is null)
            return [];

        return
        [
            .. selection.Flights.Select((flight, i) =>
            {
                // A non-empty carrier holds one entry per selected flight, so index directly and fail loudly;
                // it is empty only for a task with no ScoreNormalised terms.
                var normalised = rowNormalisedTerms.IsDefaultOrEmpty
                    ? ImmutableArray<TermContribution>.Empty
                    : rowNormalisedTerms[i];
                return new FlightScoreView(
                    ReadSequence(flight, i),
                    ProjectTerms(flight, scoreTerms),
                    ProjectNormalisedTerms(normalised, normalisedTerms));
            }),
        ];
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

    /// <summary>Post-normalisation contributions: index <c>i</c> is the <c>ScoreNormalised[i]</c>
    /// term, which supplies <c>MetricRef</c> and <c>TermIndex</c>.</summary>
    private static ImmutableArray<ScoreTermView> ProjectNormalisedTerms(
        ImmutableArray<TermContribution> contributions,
        ImmutableArray<ScoreTerm> normalisedTerms)
    {
        if (contributions.IsDefaultOrEmpty)
            return [];

        return
        [
            .. contributions.Index().Select(contribution => new ScoreTermView(
                contribution.Index,
                contribution.Index < normalisedTerms.Length
                    ? ScoreTermRefs.GetTermMetricRef(normalisedTerms[contribution.Index])
                    : null,
                contribution.Item.MetricConsumed,
                contribution.Item.Points)),
        ];
    }

    /// <summary>The flight's <c>flight.sequence</c> intrinsic, never the selection rank; the
    /// position fallback is unreachable because the interpreter always injects it.</summary>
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

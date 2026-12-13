// What is recorded for one task-round. It states facts, never a "complete" verdict, and gates
// nothing: contest running never waits on scores.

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

/// <summary>MissingMetrics: declared, not recorded. AwaitingCapture: the subset scoring awaits, excluding
/// metrics with an assumed value, unread ones, and IsRecorded ones (5.5.11.7 e: blank scores zero).</summary>
public sealed record FlightGapsView(
    int Sequence,
    ImmutableArray<string> MissingMetrics,
    ImmutableArray<string> AwaitingCapture);

/// <summary>One live Entry's gapped flights — only Entries with at least one gap appear.</summary>
public sealed record EntryGapsView(
    EntryId EntryRef,
    CompetitorId CompetitorRef,
    ReflightRole Role,
    ImmutableArray<FlightGapsView> Flights);

/// <summary>One recorded field-spot assignment; what the label means physically is the venue's.</summary>
public sealed record GroupSpotView(int Spot, CompetitorId CompetitorRef);

/// <summary>Expected is the draw minus withdrawn competitors, so a no-show reads NotRecorded.
/// Empty Spots means unassigned; a withdrawn competitor's spot stays listed.</summary>
public sealed record GroupRecordingView(
    GroupId GroupRef,
    int Ordinal,
    GroupKind Kind,
    ImmutableArray<CompetitorId> ExpectedCompetitorRefs,
    ImmutableArray<CompetitorId> NotRecordedCompetitorRefs,
    ImmutableArray<CompetitorId> RecordedWithoutFlightCompetitorRefs,
    ImmutableArray<EntryGapsView> MetricGaps,
    ImmutableArray<GroupSpotView> Spots);

/// <summary>A declared metric; a null WhenNotRecorded means no assumed value, so an
/// uncaptured referenced metric awaits capture.</summary>
public sealed record DeclaredMetricView(string Name, MeasuredValue? WhenNotRecorded);

/// <summary>One task-round's recording status — the GET /task-round-recording response shape.</summary>
public sealed record TaskRoundRecordingView(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string TaskRef,
    ImmutableArray<DeclaredMetricView> Metrics,
    ImmutableArray<GroupRecordingView> Groups);

public readonly record struct GetTaskRoundRecording(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId? GroupRef) : IQuery<TaskRoundRecordingView>;

public sealed partial class GetTaskRoundRecordingHandler(IEventStore eventStore, IEntryQuery entryQuery)
    : IQueryHandler<GetTaskRoundRecording, TaskRoundRecordingView>
{
    public async Task<Result<TaskRoundRecordingView>> HandleAsync(
        GetTaskRoundRecording query, CancellationToken cancellationToken)
    {
        var competitionLoaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (competitionLoaded.IsFailure)
        {
            return Result<TaskRoundRecordingView>.Failure(
                competitionLoaded.Code!, competitionLoaded.Message!, competitionLoaded.Defects);
        }

        var competition = competitionLoaded.Value.Competition;

        var phase = competition.Phases.FirstOrDefault(p => p.Ordinal == query.PhaseOrdinal);
        if (phase is null)
        {
            return Result<TaskRoundRecordingView>.Failure(
                "taskRoundRecording.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No phase with ordinal {query.PhaseOrdinal}."));
        }

        var round = phase.Rounds.FirstOrDefault(r => r.Ordinal == query.RoundOrdinal);
        if (round is null)
        {
            return Result<TaskRoundRecordingView>.Failure(
                "taskRoundRecording.taskRoundNotFound",
                string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {query.RoundOrdinal} in phase {query.PhaseOrdinal}."));
        }

        var taskRound = round.TaskRounds.FirstOrDefault(tr => tr.Ordinal == query.TaskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<TaskRoundRecordingView>.Failure(
                "taskRoundRecording.taskRoundNotFound",
                string.Create(CultureInfo.InvariantCulture, $"No task-round with ordinal {query.TaskRoundOrdinal} in round {query.RoundOrdinal}."));
        }

        var groups = taskRound.Groups;
        if (query.GroupRef is { } groupRef)
        {
            groups = [.. groups.Where(g => g.Id == groupRef)];
            if (groups.IsEmpty)
            {
                return Result<TaskRoundRecordingView>.Failure(
                    "taskRoundRecording.groupNotFound", $"No group with id {groupRef} in this task-round.");
            }
        }

        var taskDefinition = competition.AdoptedRules.Definition.FindTask(taskRound.TaskRef);

        if (taskDefinition is null)
        {
            return Result<TaskRoundRecordingView>.Failure(
                "taskRoundRecording.taskNotDeclared",
                $"Task-round references task '{taskRound.TaskRef}', which is not declared by the adopted class definition.");
        }

        // Slicing at the exact coordinate folds only this task-round's streams.
        var summaries = await entryQuery.FindAsync(
            query.CompetitionRef,
            phaseOrdinal: query.PhaseOrdinal,
            roundOrdinal: query.RoundOrdinal,
            taskRoundOrdinal: query.TaskRoundOrdinal,
            groupRef: query.GroupRef,
            competitorRef: null, cancellationToken: cancellationToken);

        var loadedEntries = await LoadEntriesAsync(summaries, cancellationToken);
        if (loadedEntries.IsFailure)
        {
            return Result<TaskRoundRecordingView>.Failure(
                loadedEntries.Code!, loadedEntries.Message!, loadedEntries.Defects);
        }

        var entries = loadedEntries.Value;

        // Both sets come from the Domain walk the engine resolves absences with, never re-derived here.
        var referencedMetrics = FlightMetricResolution.ReferencedMetrics(taskDefinition);
        var isRecordedReferencedMetrics = FlightMetricResolution.IsRecordedReferencedMetrics(taskDefinition);

        var groupViews = RecordingCore.ComputeGroupViews(
            competition, query.PhaseOrdinal, query.RoundOrdinal, query.TaskRoundOrdinal,
            groups, entries, taskDefinition.Metrics, referencedMetrics, isRecordedReferencedMetrics);

        return Result<TaskRoundRecordingView>.Success(new TaskRoundRecordingView(
            query.CompetitionRef,
            query.PhaseOrdinal,
            query.RoundOrdinal,
            query.TaskRoundOrdinal,
            taskRound.TaskRef,
            [.. taskDefinition.Metrics.Select(m => new DeclaredMetricView(m.Name, m.WhenNotRecorded))],
            groupViews));
    }

}

/// <summary>Membership is by competitor, since a reflight gives two live entries; gaps are per entry.
/// Annulled entries count as neither recorded nor gapped.</summary>
internal static class RecordingCore
{
    public static ImmutableArray<GroupRecordingView> ComputeGroupViews(
        Competition competition,
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        ImmutableArray<Group> groups,
        IReadOnlyDictionary<EntryId, Entry> entries,
        ImmutableArray<MetricDefinition> declaredMetrics,
        IReadOnlySet<string> referencedMetrics,
        IReadOnlySet<string> isRecordedReferencedMetrics)
    {
        var competitorsById = competition.Competitors.ToDictionary(c => c.Id);

        var views = new List<GroupRecordingView>(groups.Length);

        foreach (var group in groups)
        {
            // Draw order preserved everywhere: Expected keeps Group.CompetitorRefs'
            // order, and the other two lists keep Expected's relative order.
            var expected = group.CompetitorRefs
                .Where(c => competitorsById.TryGetValue(c, out var competitor) && competitor.WithdrawnAt is null)
                .ToImmutableArray();
            var expectedSet = expected.ToImmutableHashSet();

            var liveEntries = entries.Values
                .Where(e => e.Annulment is null
                         && e.PhaseOrdinal == phaseOrdinal
                         && e.RoundOrdinal == roundOrdinal
                         && e.TaskRoundOrdinal == taskRoundOrdinal
                         && e.GroupRef == group.Id
                         && expectedSet.Contains(e.CompetitorRef))
                .OrderBy(e => e.Id.Value)
                .ToImmutableArray();

            var recorded = expected
                .Where(c => liveEntries.Any(e => e.CompetitorRef == c))
                .ToImmutableArray();
            var flown = recorded
                .Where(c => liveEntries.Any(e => e.CompetitorRef == c && e.Flights.Length > 0))
                .ToImmutableHashSet();
            var notRecorded = expected.Where(c => !recorded.Contains(c)).ToImmutableArray();
            var recordedWithoutFlight = recorded.Where(c => !flown.Contains(c)).ToImmutableArray();

            var metricGaps = liveEntries
                .Select(entry => new EntryGapsView(
                    entry.Id,
                    entry.CompetitorRef,
                    entry.Role,
                    [.. entry.Flights
                        .Select(flight =>
                        {
                            // Await only referenced metrics with no assumed value. An IsRecorded-referenced one is excluded:
                            // its absence is the gate's false, not an await.
                            var absent = declaredMetrics
                                .Where(metric => !flight.Measurements.Any(m => m.Metric == metric.Name))
                                .ToImmutableArray();
                            return new FlightGapsView(
                                flight.Sequence,
                                [.. absent.Select(metric => metric.Name)],
                                [.. absent
                                    .Where(metric => referencedMetrics.Contains(metric.Name)
                                                  && metric.WhenNotRecorded is null
                                                  && !isRecordedReferencedMetrics.Contains(metric.Name))
                                    .Select(metric => metric.Name)]);
                        })
                        .Where(gaps => !gaps.MissingMetrics.IsEmpty)]))
                .Where(gaps => !gaps.Flights.IsEmpty)
                .ToImmutableArray();

            // Spots as recorded, sorted for the view. Empty means unassigned; a withdrawn competitor's
            // spot stays listed.
            var spots = group.Spots
                .OrderBy(s => s.Spot)
                .Select(s => new GroupSpotView(s.Spot, s.CompetitorRef))
                .ToImmutableArray();

            views.Add(new GroupRecordingView(
                group.Id, group.Ordinal, group.Kind, expected, notRecorded, recordedWithoutFlight, metricGaps, spots));
        }

        return [.. views];
    }
}

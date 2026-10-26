// GetTaskRoundEntries — kanban/completed/ui_task-round-entries-read.md WI-2.
//
// Every Entry of one task-round in GET /entry's EntryView shape, in one read:
// the Score area's task-round page polls this instead of /entries plus one
// /entry per Entry. Folds each matched stream per call (D1: no new read
// model, LADR-0001 §3) and builds each view with EntryViewBuilder, the same
// function GetEntryHandler uses.
//
// A filter that matches nothing is an empty list, never a not-found (D4) —
// so the Competition is loaded only once the index has returned an Entry.
// The result is in a total, stable order (D5): group Ordinal, competitor
// number, ReflightRole, EntryId. An Entry whose stream, Competition,
// task-round, group or competitor cannot be resolved is a data defect:
// taskRoundEntries.inconsistent, never a guessed order.

using System.Globalization;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Entries;

public readonly record struct GetTaskRoundEntries(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId? GroupRef) : IQuery<IReadOnlyList<EntryView>>;

public sealed class GetTaskRoundEntriesHandler(IEventStore eventStore, IEntryQuery entryQuery)
    : IQueryHandler<GetTaskRoundEntries, IReadOnlyList<EntryView>>
{
    /// <summary>The failure code for an Entry the Competition cannot place (D5).</summary>
    public const string InconsistentCode = "taskRoundEntries.inconsistent";

    public async Task<Result<IReadOnlyList<EntryView>>> HandleAsync(GetTaskRoundEntries query, CancellationToken cancellationToken)
    {
        var summaries = await entryQuery.FindAsync(
            query.CompetitionRef,
            query.PhaseOrdinal,
            query.RoundOrdinal,
            query.TaskRoundOrdinal,
            query.GroupRef,
            competitorRef: null, cancellationToken: cancellationToken);

        // D4: nothing matched — empty, without asking whether the Competition exists.
        if (summaries.Count == 0)
        {
            return Result<IReadOnlyList<EntryView>>.Success([]);
        }

        var competitionLoaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (competitionLoaded.IsFailure)
        {
            if (competitionLoaded.Code != CompetitionNotFoundCode)
            {
                return Result<IReadOnlyList<EntryView>>.Failure(
                    competitionLoaded.Code!, competitionLoaded.Message!, competitionLoaded.Defects);
            }

            return Inconsistent([.. summaries.Select(s => Defect(s.Id, $"its competition {s.CompetitionRef} has no stream"))]);
        }

        var competition = competitionLoaded.Value.Competition;
        var keyed = new List<(int GroupOrdinal, int CompetitorNumber, EntryView View)>(summaries.Count);
        var defects = new List<Defect>();

        foreach (var summaryId in summaries.Select(s => s.Id))
        {
            var loaded = await EntryLoader.LoadAsync(eventStore, summaryId, cancellationToken);
            if (loaded.IsFailure)
            {
                if (loaded.Code != EntryNotFoundCode)
                {
                    return Result<IReadOnlyList<EntryView>>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
                }

                // An index row with no stream is the same index/stream defect
                // as a missing Competition — never entry.notFound's 404 on a
                // filter route.
                defects.Add(Defect(summaryId, "its stream is empty"));
                continue;
            }

            var entry = loaded.Value.Entry;

            // D5: the group is looked up in the Entry's own task-round only.
            var group = competition.Phases.FirstOrDefault(p => p.Ordinal == entry.PhaseOrdinal)?
                .Rounds.FirstOrDefault(r => r.Ordinal == entry.RoundOrdinal)?
                .TaskRounds.FirstOrDefault(tr => tr.Ordinal == entry.TaskRoundOrdinal)?
                .Groups.FirstOrDefault(g => g.Id == entry.GroupRef);
            var competitor = competition.Competitors.FirstOrDefault(c => c.Id == entry.CompetitorRef);

            if (group is null)
            {
                defects.Add(Defect(entry.Id, string.Create(
                    CultureInfo.InvariantCulture,
                    $"its group {entry.GroupRef} is not drawn in phase {entry.PhaseOrdinal}, round {entry.RoundOrdinal}, task-round {entry.TaskRoundOrdinal}")));
            }

            if (competitor is null)
            {
                defects.Add(Defect(entry.Id, $"its competitor {entry.CompetitorRef} is not registered"));
            }

            if (group is not null && competitor is not null)
            {
                keyed.Add((group.Ordinal, competitor.CompetitorNumber, EntryViewBuilder.From(entry)));
            }
        }

        if (defects.Count > 0)
        {
            return Inconsistent(defects);
        }

        IReadOnlyList<EntryView> ordered = [.. keyed
            .OrderBy(k => k.GroupOrdinal)
            .ThenBy(k => k.CompetitorNumber)
            .ThenBy(k => (int)k.View.Role)
            .ThenBy(k => k.View.Id.Value)
            .Select(k => k.View)];

        return Result<IReadOnlyList<EntryView>>.Success(ordered);
    }

    private const string CompetitionNotFoundCode = "competition.notFound";

    private const string EntryNotFoundCode = "entry.notFound";

    private static Defect Defect(EntryId entryId, string problem) =>
        new(InconsistentCode, $"entries/{entryId}", $"Entry {entryId}: {problem}.");

    private static Result<IReadOnlyList<EntryView>> Inconsistent(IReadOnlyList<Defect> defects) =>
        Result<IReadOnlyList<EntryView>>.Failure(
            InconsistentCode,
            "The competition cannot place every Entry of this task-round; the stored data is inconsistent.",
            defects);
}

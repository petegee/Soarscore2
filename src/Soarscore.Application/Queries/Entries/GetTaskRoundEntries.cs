// GetTaskRoundEntries — kanban/in-progress/ui_task-round-entries-read.md WI-2.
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
// number, ReflightRole, EntryId. An Entry whose Competition, task-round,
// group or competitor cannot be resolved is a data defect:
// taskRoundEntries.inconsistent, never a guessed order.

using Soarscore.Domain;
using Soarscore.Domain.Competitions;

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

    public Task<Result<IReadOnlyList<EntryView>>> HandleAsync(GetTaskRoundEntries query, CancellationToken cancellationToken)
    {
        _ = (eventStore, entryQuery);
        // Contract stub (start-story §4): the red tests fail on this until the
        // green step replaces the body; the suppression goes with it.
#pragma warning disable MA0025
        throw new NotImplementedException();
#pragma warning restore MA0025
    }
}

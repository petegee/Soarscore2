// The `entry_index` read model's fold, a plain function independent of the store.

using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Entries;

public static class EntryProjection
{
    /// <summary>
    /// Creates the row from EntryOpened; every other event passes through, since scores are never
    /// projected (LADR-0001 §3).
    /// </summary>
    public static EntrySummary? Apply(EntrySummary? current, EntryEvent @event) =>
        @event switch
        {
            EntryOpened e => new EntrySummary(
                e.Id, e.CompetitionRef, e.PhaseOrdinal, e.RoundOrdinal, e.TaskRoundOrdinal, e.GroupRef, e.CompetitorRef, e.Role),
            _ => current,
        };
}

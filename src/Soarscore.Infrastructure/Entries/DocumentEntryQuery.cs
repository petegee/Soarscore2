// Reads `entry_index` only. Strong-typed ids are stored as nested JSON objects, which Marten's LINQ
// mistakes for a bare uuid, so the id filters run in memory; the plain int filters do not.

using JasperFx.Events.Documents;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Infrastructure.Entries;

public sealed class DocumentEntryQuery(IDocumentSessionFactory sessions) : IEntryQuery
{
    public async Task<IReadOnlyList<EntrySummary>> FindAsync(
        CompetitionId competitionRef,
        int? phaseOrdinal,
        int? roundOrdinal,
        int? taskRoundOrdinal,
        GroupId? groupRef,
        CompetitorId? competitorRef,
        EntryId? entryRef = null,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();

        // The shared ToListAsync returns IReadOnlyList; only LINQ-to-Objects is applied to it.
        var all = await session.Query<EntrySummary>().ToListAsync(cancellationToken);

        // EntryId is globally unique, so with entryRef the competitionRef is not applied: the
        // capture-policy check does not yet know it.
        var results = entryRef is { } singleEntry
            ? all.Where(s => s.Id == singleEntry)
            : all.Where(s => s.CompetitionRef == competitionRef);

        if (phaseOrdinal is not null)
        {
            results = results.Where(s => s.PhaseOrdinal == phaseOrdinal.Value);
        }

        if (roundOrdinal is not null)
        {
            results = results.Where(s => s.RoundOrdinal == roundOrdinal.Value);
        }

        if (taskRoundOrdinal is not null)
        {
            results = results.Where(s => s.TaskRoundOrdinal == taskRoundOrdinal.Value);
        }

        if (groupRef is not null)
        {
            results = results.Where(s => s.GroupRef == groupRef.Value);
        }

        if (competitorRef is not null)
        {
            results = results.Where(s => s.CompetitorRef == competitorRef.Value);
        }

        return [.. results];
    }
}

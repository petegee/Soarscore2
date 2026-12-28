// ICompetitionsQuery over the `competitions` read model, never the event log, using JasperFx's
// store-agnostic document contracts.

using JasperFx.Events.Documents;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Infrastructure.Competitions;

public sealed class DocumentCompetitionsQuery(IDocumentSessionFactory sessions) : ICompetitionsQuery
{
    public async Task<IReadOnlyList<CompetitionSummary>> SearchAsync(DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var query = session.Query<CompetitionSummary>();

        if (onOrAfter is not null)
        {
            query = query.Where(s => s.StartDate >= onOrAfter.Value);
        }

        if (!string.IsNullOrWhiteSpace(classContentHash))
        {
            query = query.Where(s => s.ClassContentHash == classContentHash);
        }

        return await query.ToListAsync(cancellationToken);
    }

    // Ids are filtered in memory: they are stored as nested JSON objects, which a server-side Where
    // would treat as a bare uuid. The read model has one row per competition.
    public async Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<CompetitionSummary>().ToListAsync(cancellationToken);
        return all.FirstOrDefault(s => s.Id == competitionRef)?.CapturePolicy;
    }

    // Ids filtered in memory, as above. SingleOrDefault: a person holds at most one competitor per
    // competition, so a second row is corruption to surface, never an arbitrary authz pick.
    public async Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<CompetitionCompetitorRow>().ToListAsync(cancellationToken);
        return all
            .Where(r => r.CompetitionRef == competitionRef && r.PersonRef == personId)
            .Select(r => new CompetitorLookup(r.Id, r.WithdrawnAt))
            .SingleOrDefault();
    }

    // Ids filtered in memory, as above.
    public async Task<IReadOnlyList<CompetitionCompetitorRow>> FindCompetitorRowsForPersonAsync(PersonId personId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<CompetitionCompetitorRow>().ToListAsync(cancellationToken);
        return [.. all.Where(r => r.PersonRef == personId)];
    }
}

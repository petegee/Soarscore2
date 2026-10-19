// The document-store adapter for ICompetitionsQuery — kanban/completed/create-competition-steel-thread-plan.md
// WI-1. Reads the `competitions` read model only; never the event log.
// Mirrors CompetitionClasses/DocumentClassLibraryQuery.cs.
//
// Written against JasperFx's store-agnostic document contracts rather than
// Marten's own types — kanban/completed/jasperfx-shared-store-contracts.md
// WI-2. The store underneath is still Marten; this class no longer names it.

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
        IQueryable<CompetitionSummary> query = session.Query<CompetitionSummary>();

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

    // authentication-and-authorisation.md WI-5 — the capture-policy policy's
    // one read. A real read already (no WI-8 dependency): the summary carries
    // the policy (WI-5's positional append) and CompetitionProjection folds
    // CapturePolicyConfigured onto it, so the store-backed tests in WI-8 need
    // no adapter change — only the event-type map entries.
    //
    // In-memory id filter, DocumentEntryQuery's header finding applied to
    // CompetitionId (strong-typed ids are stored as nested JSON objects, so a
    // server-side Where would duck-type straight onto a bare uuid). The
    // competitions read model is one row per competition ever — the same
    // trade FindByIdsAsync makes for people.
    public async Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<CompetitionSummary>().ToListAsync(cancellationToken);
        return all.FirstOrDefault(s => s.Id == competitionRef)?.CapturePolicy;
    }

    // kanban/completed/ss_capture-policy-modes.md WI-1 — the D10 capture-policy
    // policy's second read (CompetitorsOnly / OwnEntryOnly). Same in-memory
    // id-filter precedent as FindCapturePolicyAsync above and
    // DocumentEntryQuery's header finding: PersonRef/CompetitionRef are
    // strong-typed ids stored as nested JSON objects, so a server-side Where
    // would duck-type straight onto a bare uuid. The row count is field-scale
    // (one row per registered competitor ever), so loading every row and
    // filtering in plain C# is the same legitimate trade the entry index
    // makes. SingleOrDefault, not First: Decision 3's mapping is 0..1 (one
    // person holds at most one competitor per competition —
    // Competition.cs's ValidateNotAlreadyRegistered), so a second row is data
    // corruption to surface, never an arbitrary pick for an authz decision.
    public async Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<CompetitionCompetitorRow>().ToListAsync(cancellationToken);
        return all
            .Where(r => r.CompetitionRef == competitionRef && r.PersonRef == personId)
            .Select(r => new CompetitorLookup(r.Id, r.WithdrawnAt))
            .SingleOrDefault();
    }
}

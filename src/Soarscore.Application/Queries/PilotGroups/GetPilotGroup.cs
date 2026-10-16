// kanban/in-progress/pilot-groups.md WI-4. Served by folding the stream,
// never from the `people` read model — high-level-architecture.md: "If
// querying by ID, then you must use load the stream." This is the one query
// IPeopleQuery deliberately has no method for (IPeopleQuery.cs) —
// FindPilotGroupsByOwnerAsync is the cross-stream listing, this is the
// single-group fold.
//
// A record struct, not a record class: MapQuery<TQuery, TResult> binds this
// type directly from the query string via [AsParameters] (PilotGroupId.Parse,
// Domain/PilotGroups/PilotGroup.cs), so it is the wire shape as well as the
// dispatch message — no separate Api-layer DTO (GetPerson.cs's precedent).

using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Shared.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Queries.PilotGroups;

/// <summary>One fielded member: the display name for a person ref. Name is the
/// only person-sourced field — never contact details, club, roles, or links
/// (GetCompetitionRoster's precedent).</summary>
public sealed record PilotGroupMemberView(PersonId PersonRef, string Name);

/// <summary>The GET /pilot-group response shape: the folded aggregate plus its
/// members' display names joined server-side — never the read-model row.</summary>
public sealed record PilotGroupView(
    PilotGroupId Id,
    PersonId Owner,
    string Name,
    IReadOnlyList<PilotGroupMemberView> Members);

public readonly record struct GetPilotGroup(PilotGroupId Id) : IQuery<PilotGroupView>;

public sealed class GetPilotGroupHandler(
    IEventStore eventStore, IPeopleQuery peopleQuery, ICurrentUser currentUser)
    : IQueryHandler<GetPilotGroup, PilotGroupView>
{
    public async Task<Result<PilotGroupView>> HandleAsync(GetPilotGroup query, CancellationToken cancellationToken)
    {
        var loaded = await PilotGroupLoader.LoadAsync(eventStore, query.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PilotGroupView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var group = loaded.Value.Group;

        // A deleted group is gone from the picker: notFound, never the fold
        // with a tombstone marker — the stream keeps the history, the query
        // forgets it (the projection's null-fold precedent).
        if (group.DeletedAt is not null)
        {
            return Result<PilotGroupView>.Failure("pilotGroup.notFound", $"No pilot group found with id {query.Id}.");
        }

        // Owner isolation (invariant 4): a handler-resolved fact, the
        // ContactDetailsPolicy precedent — not an auth gate. Anonymous (null
        // PersonId under none) and unlinked callers fail the same lifted
        // comparison with no principal-shape branch; the pipeline's
        // AuthenticatedPolicy owns the anonymous-vs-unlinked denial before any
        // handler runs.
        if (group.Owner != currentUser.PersonId)
        {
            return Result<PilotGroupView>.Failure("auth.forbidden", "This pilot group belongs to another organiser.");
        }

        // Member names are never denormalised — joined here server-side via
        // FindByIdsAsync, exactly the GetCompetitionRoster shape (fold stream
        // → batch names → project Name only). A person missing from the read
        // model degrades to its id string, the roster's "competitor #n"
        // precedent; Person is never deleted, so the window is read-model lag
        // only. No /people call and no organiser-only read is needed to render
        // a group.
        var namesByPerson = (await peopleQuery.FindByIdsAsync(group.Members, cancellationToken))
            .ToDictionary(p => p.Id, p => p.Name);

        return Result<PilotGroupView>.Success(new PilotGroupView(
            group.Id,
            group.Owner,
            group.Name,
            group.Members
                .Select(m => new PilotGroupMemberView(
                    m,
                    namesByPerson.TryGetValue(m, out var name) ? name : m.Value.ToString()))
                .ToList()));
    }
}

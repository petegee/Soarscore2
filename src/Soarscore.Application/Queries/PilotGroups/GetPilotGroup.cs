// One pilot group, folded from its stream rather than the `people` read model. A record struct
// because MapQuery binds it straight from the query string, so it is also the wire shape.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.PilotGroups;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Queries.PilotGroups;

/// <summary>One fielded member. The name is the only person-sourced field: never contact
/// details, club, roles or links.</summary>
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

        // A deleted group reads as notFound; only the stream keeps its history.
        if (group.DeletedAt is not null)
        {
            return Result<PilotGroupView>.Failure("pilotGroup.notFound", $"No pilot group found with id {query.Id}.");
        }

        // Owner isolation: anonymous and unlinked callers have a null PersonId and fail the same
        // comparison; the pipeline's AuthenticatedPolicy owns the authentication denial.
        if (group.Owner != currentUser.PersonId)
        {
            return Result<PilotGroupView>.Failure("auth.forbidden", "This pilot group belongs to another organiser.");
        }

        // Names are joined here, never denormalised. A person missing from the read model
        // (lag only, as Person is never deleted) shows as the id string.
        var namesByPerson = (await peopleQuery.FindByIdsAsync(group.Members, cancellationToken))
            .ToDictionary(p => p.Id, p => p.Name);

        return Result<PilotGroupView>.Success(new PilotGroupView(
            group.Id,
            group.Owner,
            group.Name,
            [.. group.Members
                .Select(m => new PilotGroupMemberView(
                    m,
                    namesByPerson.TryGetValue(m, out var name) ? name : m.Value.ToString()))]));
    }
}

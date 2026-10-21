// kanban/completed/widen-audit-endpoint-to-person-and-class-streams.md.
// The audit view of one Person stream: who granted a role, who bound an
// identity (the actor is recorded on every append — LADR-0001 §9). Served by
// reading the stream raw, like GetPerson; no read model, no enumeration — the
// caller supplies the id. SelfOrOrganiser, exactly GetPerson's gate: the
// stream carries identity and contact data (with includePayload).

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

public readonly record struct GetPersonEventLog(PersonId Id, bool IncludePayload = false)
    : IQuery<EventLogStreamView>, ISelfPersonCommand
{
    PersonId ISelfPersonCommand.PersonRef => Id;
}

public sealed class GetPersonEventLogHandler(IEventStore eventStore) : IQueryHandler<GetPersonEventLog, EventLogStreamView>
{
    public async Task<Result<EventLogStreamView>> HandleAsync(GetPersonEventLog query, CancellationToken cancellationToken)
    {
        var read = await eventStore.ReadStreamAsync(query.Id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<EventLogStreamView>.Failure(read.Code!, read.Message!, read.Defects);
        }

        if (read.Value.Count == 0)
        {
            return Result<EventLogStreamView>.Failure("person.notFound", $"No person found with id {query.Id}.");
        }

        return Result<EventLogStreamView>.Success(GetCompetitionEventLogHandler.StreamView(
            query.Id.Value, "person", null, read.Value, query.IncludePayload,
            new EventLogNames(ImmutableDictionary<CompetitorId, string>.Empty)));
    }
}

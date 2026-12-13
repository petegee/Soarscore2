// Audit view of one person stream, read raw. Self-or-organiser, as GetPerson, since it holds
// identity and contact data.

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

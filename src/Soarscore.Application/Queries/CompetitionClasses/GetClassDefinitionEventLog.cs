// Audit view of one class definition's stream, by content hash. Organiser-only: actor
// identifiers are audit data.

using System.Collections.Immutable;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.CompetitionClasses;

public readonly record struct GetClassDefinitionEventLog(string ContentHash, bool IncludePayload = false)
    : IQuery<EventLogStreamView>;

public sealed class GetClassDefinitionEventLogHandler(IEventStore eventStore)
    : IQueryHandler<GetClassDefinitionEventLog, EventLogStreamView>
{
    public async Task<Result<EventLogStreamView>> HandleAsync(GetClassDefinitionEventLog query, CancellationToken cancellationToken)
    {
        var streamId = ClassDefinitionStreamId.From(query.ContentHash);
        var read = await eventStore.ReadStreamAsync(streamId, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<EventLogStreamView>.Failure(read.Code!, read.Message!, read.Defects);
        }

        if (read.Value.Count == 0)
        {
            return Result<EventLogStreamView>.Failure(
                "classDefinition.notFound", $"No class definition found with content hash {query.ContentHash}.");
        }

        return Result<EventLogStreamView>.Success(GetCompetitionEventLogHandler.StreamView(
            streamId, "classDefinition", query.ContentHash, read.Value, query.IncludePayload,
            new EventLogNames(ImmutableDictionary<CompetitorId, string>.Empty)));
    }
}

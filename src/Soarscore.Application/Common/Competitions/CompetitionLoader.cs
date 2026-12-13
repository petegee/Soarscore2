// Read and fold a Competition, returning the version for the next Exact append.

using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Common.Competitions;

internal static class CompetitionLoader
{
    public static async Task<Result<(Competition Competition, long Version)>> LoadAsync(
        IEventStore eventStore, CompetitionId id, CancellationToken cancellationToken)
    {
        var read = await eventStore.ReadStreamAsync(id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<(Competition, long)>.Failure(read.Code!, read.Message!, read.Defects);
        }

        var events = read.Value.Select(r => r.Event).ToList();
        if (events.Count == 0)
        {
            return Result<(Competition, long)>.Failure("competition.notFound", $"No competition found with id {id}.");
        }

        var competition = events.Aggregate((Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;
        return Result<(Competition, long)>.Success((competition, events.Count));
    }
}

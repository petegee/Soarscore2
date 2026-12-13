// Read and fold a PilotGroup, returning the version for the next Exact append.

using Soarscore.Domain;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Common.PilotGroups;

internal static class PilotGroupLoader
{
    public static async Task<Result<(PilotGroup Group, long Version)>> LoadAsync(
        IEventStore eventStore, PilotGroupId id, CancellationToken cancellationToken)
    {
        var read = await eventStore.ReadStreamAsync(id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<(PilotGroup, long)>.Failure(read.Code!, read.Message!, read.Defects);
        }

        var events = read.Value.Select(r => r.Event).ToList();
        if (events.Count == 0)
        {
            return Result<(PilotGroup, long)>.Failure("pilotGroup.notFound", $"No pilot group found with id {id}.");
        }

        var group = events.Aggregate((PilotGroup?)null, (current, e) => PilotGroup.Apply(current, (PilotGroupEvent)e))!;
        return Result<(PilotGroup, long)>.Success((group, events.Count));
    }
}

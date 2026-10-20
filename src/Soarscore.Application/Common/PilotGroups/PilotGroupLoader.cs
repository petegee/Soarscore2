// Shared by every WI-3 handler and the WI-4 GetPilotGroup query handler: read
// the stream, fold it, hand back both the aggregate and the version the next
// append must be Exact() against. Not a port — a private helper over the
// IEventStore port, so it stays internal to this project. Mirrors
// People/PersonLoader.cs — the fold requires a non-null current after
// PilotGroupCreated (PilotGroup.cs's Require helper throws on any other event
// folded with no current), so this follows PersonLoader's pattern rather than
// ClassDefinitionLoader's.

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

// Pilot-group rows of the `people` read model. Member names are never denormalised here;
// query handlers join them at read time.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Queries.PilotGroups;

/// <summary>Read-side row for one <see cref="PilotGroup"/>; not authoritative, since
/// <c>GetPilotGroup</c> folds the stream.</summary>
public sealed record PilotGroupSummary(
    PilotGroupId Id,
    PersonId Owner,
    string Name,
    IReadOnlyList<PersonId> Members);

public static class PilotGroupProjection
{
    /// <summary>Folds one event onto the summary. A duplicate member add changes nothing.
    /// <see cref="PilotGroupDeleted"/> returns null; each store adapter must then delete the document.</summary>
    public static PilotGroupSummary? Apply(PilotGroupSummary? current, PilotGroupEvent @event) =>
        @event switch
        {
            PilotGroupCreated e => new PilotGroupSummary(e.Id, e.Owner, e.Name, e.Members),
            PilotGroupRenamed e => Require(current, e) with { Name = e.Name },
            PilotGroupMemberAdded e => Add(Require(current, e), e),
            PilotGroupMemberRemoved e => Remove(Require(current, e), e),
            PilotGroupDeleted e => Delete(Require(current, e)),
            _ => throw new ArgumentException($"Unknown PilotGroupEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static PilotGroupSummary Require(PilotGroupSummary? current, PilotGroupEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} projected with no current summary — a change event can never be first in the stream.", nameof(@event));

    private static PilotGroupSummary Add(PilotGroupSummary current, PilotGroupMemberAdded @event) =>
        current.Members.Contains(@event.PersonRef)
            ? current
            : current with { Members = [.. current.Members, @event.PersonRef] };

    private static PilotGroupSummary Remove(PilotGroupSummary current, PilotGroupMemberRemoved @event) =>
        current with { Members = [.. current.Members.Where(m => m != @event.PersonRef)] };

    [SuppressMessage("Major Code Smell", "S1172:Unused method parameters should be removed",
        Justification = "Taking the required summary keeps Require() on the delete path: a delete can never be the first event")]
    private static PilotGroupSummary? Delete(PilotGroupSummary _) => null;
}

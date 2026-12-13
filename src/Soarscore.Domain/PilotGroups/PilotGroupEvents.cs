// Creation carries the initial members so one call builds a usable group; change events are
// stream-scoped and carry no Id.

using System.Text.Json.Serialization;
using Soarscore.Domain.People;

namespace Soarscore.Domain.PilotGroups;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(PilotGroupCreated), "pilotGroupCreated")]
[JsonDerivedType(typeof(PilotGroupRenamed), "pilotGroupRenamed")]
[JsonDerivedType(typeof(PilotGroupMemberAdded), "pilotGroupMemberAdded")]
[JsonDerivedType(typeof(PilotGroupMemberRemoved), "pilotGroupMemberRemoved")]
[JsonDerivedType(typeof(PilotGroupDeleted), "pilotGroupDeleted")]
public abstract record PilotGroupEvent : IDomainEvent
{
    private protected PilotGroupEvent() { }
}

/// <summary>The creation event — mints the stream at <see cref="Id"/>.</summary>
public sealed record PilotGroupCreated(
    PilotGroupId Id,
    PersonId Owner,
    string Name,
    IReadOnlyList<PersonId> Members,
    DateTimeOffset At) : PilotGroupEvent;

public sealed record PilotGroupRenamed(
    string Name,
    DateTimeOffset At) : PilotGroupEvent;

public sealed record PilotGroupMemberAdded(
    PersonId PersonRef,
    DateTimeOffset At) : PilotGroupEvent;

public sealed record PilotGroupMemberRemoved(
    PersonId PersonRef,
    DateTimeOffset At) : PilotGroupEvent;

public sealed record PilotGroupDeleted(
    DateTimeOffset At) : PilotGroupEvent;

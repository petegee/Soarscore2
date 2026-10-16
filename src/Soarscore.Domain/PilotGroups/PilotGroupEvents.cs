// Event contracts for the PilotGroup aggregate — kanban/in-progress/pilot-groups.md WI-1.
//
// Creation carries the initial members so one call builds a usable working
// set (the stub's "creation-time aid"); change events carry no Id
// (stream-scoped, RoleGranted's precedent).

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

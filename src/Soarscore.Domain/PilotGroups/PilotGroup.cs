// An organiser's private list of people to pick from when building a field; no draw, score
// or capture reads it. Names match case-sensitively; per-owner uniqueness is not checked here.

using System.Collections.Immutable;
using Soarscore.Domain.People;

namespace Soarscore.Domain.PilotGroups;

/// <summary><see cref="IParsable{TSelf}"/> lets Minimal API <c>[AsParameters]</c> records
/// bind this straight from the query string.</summary>
public readonly record struct PilotGroupId(Guid Value) : IParsable<PilotGroupId>
{
    public static PilotGroupId New() => new(Guid.CreateVersion7());

    public static PilotGroupId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out PilotGroupId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new PilotGroupId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>The aggregate root; nothing refers to it, so rename and delete cascade nowhere.
/// A deleted group refuses further mutation, while the stream keeps its members.</summary>
public sealed record PilotGroup
{
    public required PilotGroupId Id { get; init; }

    public required PersonId Owner { get; init; }

    public required string Name { get; init; }

    public ImmutableArray<PersonId> Members { get; init; } = [];

    public DateTimeOffset? DeletedAt { get; init; }

    // One overload per non-creation event. A duplicate add folds to no change under replay,
    // though the decide still refuses it.
    public PilotGroup Apply(PilotGroupRenamed @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Name = @event.Name };
    }

    public PilotGroup Apply(PilotGroupMemberAdded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return Members.Contains(@event.PersonRef) ? this : this with { Members = Members.Add(@event.PersonRef) };
    }

    public PilotGroup Apply(PilotGroupMemberRemoved @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Members = Members.Remove(@event.PersonRef) };
    }

    public PilotGroup Apply(PilotGroupDeleted @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { DeletedAt = @event.At };
    }

    /// <summary>Generic replay over the closed event union; a change event can never be first.</summary>
    public static PilotGroup Apply(PilotGroup? current, PilotGroupEvent @event) =>
        @event switch
        {
            PilotGroupCreated created => Create(created),
            PilotGroupRenamed e => Require(current, e).Apply(e),
            PilotGroupMemberAdded e => Require(current, e).Apply(e),
            PilotGroupMemberRemoved e => Require(current, e).Apply(e),
            PilotGroupDeleted e => Require(current, e).Apply(e),
            _ => throw new ArgumentException($"Unknown PilotGroupEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static PilotGroup Require(PilotGroup? current, PilotGroupEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} folded with no current projection — a change event can never be first in the stream.", nameof(@event));

    /// <summary>The creation event. Every stream begins with exactly one of these.</summary>
    public static PilotGroup Create(PilotGroupCreated @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return new()
        {
            Id = @event.Id,
            Owner = @event.Owner,
            Name = @event.Name,
            Members = [.. @event.Members],
        };
    }

    // Decides return the event without mutating or appending. The handler mints the id; per-owner
    // name uniqueness spans streams, so it is not checked here.
    public static Result<PilotGroupCreated> Create(
        PilotGroupId id, PersonId owner, string name, IReadOnlyList<PersonId>? members, DateTimeOffset at)
    {
        // Blank refuses before any store contact. A request omitting "members" binds null, which
        // means empty: empty groups are valid.
        var memberList = members ?? [];
        var defect = ValidateName(name) ?? ValidateDistinctMembers(memberList);
        return defect is not null
            ? Result<PilotGroupCreated>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupCreated>.Success(new PilotGroupCreated(id, owner, name, memberList, at));
    }

    public Result<PilotGroupRenamed> Rename(string name, DateTimeOffset at)
    {
        var defect = ValidateNotDeleted() ?? ValidateName(name);
        return defect is not null
            ? Result<PilotGroupRenamed>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupRenamed>.Success(new PilotGroupRenamed(name, at));
    }

    public Result<PilotGroupMemberAdded> AddMember(PersonId personRef, DateTimeOffset at)
    {
        var defect = ValidateNotDeleted()
            ?? (Members.Contains(personRef)
                ? new Defect("pilotGroup.memberAlreadyPresent", "$.personRef", "This person is already a member of this group.")
                : null);
        return defect is not null
            ? Result<PilotGroupMemberAdded>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupMemberAdded>.Success(new PilotGroupMemberAdded(personRef, at));
    }

    public Result<PilotGroupMemberRemoved> RemoveMember(PersonId personRef, DateTimeOffset at)
    {
        var defect = ValidateNotDeleted()
            ?? (!Members.Contains(personRef)
                ? new Defect("pilotGroup.memberNotFound", "$.personRef", "This person is not a member of this group.")
                : null);
        return defect is not null
            ? Result<PilotGroupMemberRemoved>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupMemberRemoved>.Success(new PilotGroupMemberRemoved(personRef, at));
    }

    public Result<PilotGroupDeleted> Delete(DateTimeOffset at)
    {
        // Deleted check first, with its own code: a double delete maps differently from mutating a
        // deleted group.
        var defect = DeletedAt is not null
            ? new Defect("pilotGroup.alreadyDeleted", "$.id", "This group has already been deleted.")
            : null;
        return defect is not null
            ? Result<PilotGroupDeleted>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupDeleted>.Success(new PilotGroupDeleted(at));
    }

    // A deleted group refuses every mutation rather than being resurrected by it.
    private Defect? ValidateNotDeleted() =>
        DeletedAt is not null
            ? new Defect("pilotGroup.deleted", "$.id", "This group has been deleted.")
            : null;

    private static Defect? ValidateName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? new Defect("pilotGroup.name.blank", "$.name", "Name must not be blank.")
            : null;

    private static Defect? ValidateDistinctMembers(IReadOnlyList<PersonId>? members) =>
        members is not null && members.Distinct().Count() != members.Count
            ? new Defect("pilotGroup.members.duplicate", "$.members", "Members must be distinct people.")
            : null;
}

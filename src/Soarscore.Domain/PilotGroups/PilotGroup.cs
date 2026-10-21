// The PilotGroup aggregate — kanban/completed/pilot-groups.md WI-1.
//
// An organiser-scoped named set of registered people kept by one organiser as
// a setup aid: the short list they pick from when building a competition's
// field, instead of searching the whole person register. A group belongs to
// exactly one organiser (Owner, a PersonId held by value — referenced across
// the boundary by id only, per docs/aggregate-roots.md's convention) and is
// visible and usable only by them. Groups are creation-time aids only: a
// competition's field records the chosen persons, never which group aided the
// pick, and no draw, score, or capture path ever reads a group.
//
// A fifth aggregate root (one stream per group), not a Person-scoped
// collection: each group gets its own version chain (no cross-group
// contention on ExpectedVersion.Exact), the mutable working-set lifecycle is
// not identity data (aggregate-roots.md §2 keeps Person free of it), and the
// lifecycle is independent of the owner's person record. The cost — a fifth
// stream kind — is contained by siting the read-model rows inside the
// existing `people` read model (Gate G0′ Option A).
//
// Empty groups are valid (a working set filled in later); no minimum, no
// maximum — the rules name no such shape, so none is invented. Names match
// exactly (ordinal, case-sensitive): "NZ Pilots" and "nz pilots" are two
// different names, and owner-scoped uniqueness is a cross-stream invariant —
// like email uniqueness (Person.cs) it is NOT checked here, but by WI-3's
// pre-read (friendly `pilotGroup.nameTaken`) with WI-6's unique compound
// index on (Owner, Name) as the arbiter.

using System.Collections.Immutable;
using Soarscore.Domain.People;

namespace Soarscore.Domain.PilotGroups;

/// <summary>
/// <see cref="IParsable{TSelf}"/> so ASP.NET's Minimal API parameter binding
/// (<c>[AsParameters]</c> query records, e.g. GetPilotGroup) can bind this
/// straight from a query-string value — no Api-layer converter needed.
/// Mirrors People/Person.cs's PersonId (ScoringTeamId's precedent).
/// </summary>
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

/// <summary>
/// The aggregate root. Referenced by nothing — no command outside the group's
/// own five reads one — so rename and delete cascade nowhere. Deleting a group
/// with members is allowed; the members (people) are unaffected. The stream is
/// the audit trail: the fold keeps the full member list even after deletion,
/// while every further mutation is refused rather than resurrecting it.
/// </summary>
public sealed record PilotGroup
{
    public required PilotGroupId Id { get; init; }

    public required PersonId Owner { get; init; }

    public required string Name { get; init; }

    public ImmutableArray<PersonId> Members { get; init; } = [];

    public DateTimeOffset? DeletedAt { get; init; }

    // One overload per non-creation event — both the domain's own fold-by-type
    // API *and* exactly what a conventional-method-discovery projection matches
    // on (Person.cs's precedent). Duplicate-add folds to no change (fold
    // tolerance under replay, the PeopleProjection Grant/Revoke precedent);
    // the *decide* still refuses it.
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

    /// <summary>
    /// Generic replay entry point for code that only has the closed union type,
    /// not the concrete event type (e.g. folding a whole stream). A change
    /// event can never be first in the stream (Person.cs's Require rule).
    /// </summary>
    public static PilotGroup? Apply(PilotGroup? current, PilotGroupEvent @event) =>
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

    // Decide functions — single event or failure (Person.Register's
    // discipline). They return the event to append; they never mutate this
    // instance and never append it themselves (that is the handler's job,
    // WI-3). The id is minted by the handler and passed in — never minted here
    // (determinism lets WI-2 compare expected against actual events).
    // Owner-scoped name uniqueness is emphatically not checked here — a decide
    // sees one stream, and the population lives across them (the
    // email-uniqueness remark, Person.cs:40-44); that is WI-3's pre-read plus
    // WI-6's unique index.
    public static Result<PilotGroupCreated> Create(
        PilotGroupId id, PersonId owner, string name, IReadOnlyList<PersonId>? members, DateTimeOffset at)
    {
        // Blank short-circuits before any other check — the handler relies on
        // this refusing unconditionally, before any store contact. A null
        // member list binds straight through from JSON when the client omits
        // "members" (the ValidateContact precedent: nullable annotations are
        // compile-time only) and normalises to empty — empty groups are valid.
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
        // Deleted-stream first like every other instance decide — but with its
        // own code: a double delete is a distinct outcome from mutating a
        // deleted group, and the 404/400 mapping reads it that way.
        var defect = DeletedAt is not null
            ? new Defect("pilotGroup.alreadyDeleted", "$.id", "This group has already been deleted.")
            : null;
        return defect is not null
            ? Result<PilotGroupDeleted>.Failure(defect.Code, defect.Message)
            : Result<PilotGroupDeleted>.Success(new PilotGroupDeleted(at));
    }

    // Deleted-stream first on all four instance decides: a deleted group is
    // gone from the picker, and mutations stay refused rather than
    // resurrecting it.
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

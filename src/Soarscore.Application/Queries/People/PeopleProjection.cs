// The `people` read model, queried across all people (email, name, roles), with identity
// rows folded beside it. A plain function independent of the store.

using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

/// <summary>
/// Non-authoritative row for one person; the stream fold is authoritative.
/// </summary>
public sealed record PersonSummary(
    PersonId Id,
    string Name,
    string Email,
    string? Phone,
    string? HomeCity,
    string? ClubName,
    // System-level roles, empty until granted. No default, so every row names every column.
    IReadOnlyList<PersonRole> Roles);

public static class PeopleProjection
{
    /// <summary>
    /// Folds like <see cref="Person.Apply(Person?, PersonEvent)"/>; IdentityLinked changes
    /// nothing, as links are separate <see cref="PersonIdentityRow"/> rows.
    /// </summary>
    public static PersonSummary Apply(PersonSummary? current, PersonEvent @event) =>
        @event switch
        {
            PersonRegistered e => new PersonSummary(e.Id, e.Name, e.Contact.Email, e.Contact.Phone, e.Contact.HomeCity, e.Club?.ClubName, []),
            PersonRenamed e => Require(current, e) with { Name = e.Name },
            ContactDetailsChanged e => Require(current, e) with { Email = e.Contact.Email, Phone = e.Contact.Phone, HomeCity = e.Contact.HomeCity },
            ClubAffiliationChanged e => Require(current, e) with { ClubName = e.Club?.ClubName },
            RoleGranted e => Grant(current, e),
            RoleRevoked e => Revoke(current, e),
            IdentityLinked e => Require(current, e),
            _ => throw new ArgumentException($"Unknown PersonEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static PersonSummary Require(PersonSummary? current, PersonEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} projected with no current summary — a change event can never be first in the stream.", nameof(@event));

    // Set semantics so replay is idempotent; the refusals belong to the decide, not the fold.
    private static PersonSummary Grant(PersonSummary? current, RoleGranted @event)
    {
        var summary = Require(current, @event);
        return summary.Roles.Contains(@event.Role)
            ? summary
            : summary with { Roles = [.. summary.Roles, @event.Role] };
    }

    private static PersonSummary Revoke(PersonSummary? current, RoleRevoked @event)
    {
        var summary = Require(current, @event);
        return summary.Roles.Contains(@event.Role)
            ? summary with { Roles = [.. summary.Roles.Where(role => role != @event.Role)] }
            : summary;
    }
}

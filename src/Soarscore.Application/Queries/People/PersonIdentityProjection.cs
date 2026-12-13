// Identity rows of the `people` read model, one per (Provider, Subject) link. Link uniqueness
// is the store's unique index's job, never this fold's. Fed only by Person streams.

using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

/// <summary>One identity link: a (Provider, Subject) pair and the Person it belongs to.
/// A person may hold several rows; the person's roles live on <see cref="PersonSummary"/>.</summary>
public sealed record PersonIdentityRow(string Provider, string Subject, PersonId PersonId);

public static class PersonIdentityProjection
{
    /// <summary><see cref="IdentityLinked"/> creates the row unconditionally, so a replay is a harmless upsert;
    /// every other change event mints nothing but still requires a current row.</summary>
    public static PersonIdentityRow? Apply(PersonIdentityRow? current, PersonEvent @event, PersonId personId)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return @event switch
        {
            IdentityLinked e => new PersonIdentityRow(e.Provider, e.Subject, personId),
            PersonRegistered => current,
            RoleGranted or RoleRevoked or PersonRenamed or ContactDetailsChanged or ClubAffiliationChanged
                => Require(current, @event),
            _ => throw new ArgumentException($"Unknown PersonEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };
    }

    private static PersonIdentityRow Require(PersonIdentityRow? current, PersonEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} projected with no current identity row — a change event can never be first in the stream.", nameof(@event));
}

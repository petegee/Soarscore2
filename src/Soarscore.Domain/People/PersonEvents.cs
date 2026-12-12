// Event contracts for the Person aggregate. There is no retirement event, so every event
// after PersonRegistered needs a current projection to fold onto.

using System.Text.Json.Serialization;

namespace Soarscore.Domain.People;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(PersonRegistered), "personRegistered")]
[JsonDerivedType(typeof(ContactDetailsChanged), "contactDetailsChanged")]
[JsonDerivedType(typeof(ClubAffiliationChanged), "clubAffiliationChanged")]
[JsonDerivedType(typeof(PersonRenamed), "personRenamed")]
[JsonDerivedType(typeof(RoleGranted), "roleGranted")]
[JsonDerivedType(typeof(RoleRevoked), "roleRevoked")]
[JsonDerivedType(typeof(IdentityLinked), "identityLinked")]
public abstract record PersonEvent : IDomainEvent
{
    private protected PersonEvent() { }
}

/// <summary>The creation event — mints the stream at <see cref="Id"/>.</summary>
public sealed record PersonRegistered(
    PersonId Id,
    string Name,
    ContactDetails Contact,
    ClubAffiliation? Club,
    DateTimeOffset At) : PersonEvent;

public sealed record ContactDetailsChanged(
    ContactDetails Contact,
    DateTimeOffset At) : PersonEvent;

/// <summary>Nullable so a club affiliation can be cleared, not just changed.</summary>
public sealed record ClubAffiliationChanged(
    ClubAffiliation? Club,
    DateTimeOffset At) : PersonEvent;

public sealed record PersonRenamed(
    string Name,
    DateTimeOffset At) : PersonEvent;

// Stream-scoped change events, so no Id. IdentityLinked comes from first sign-in or an
// organiser binding an account.
public sealed record RoleGranted(
    PersonRole Role,
    DateTimeOffset At) : PersonEvent;

public sealed record RoleRevoked(
    PersonRole Role,
    DateTimeOffset At) : PersonEvent;

/// <summary>One identity-provider account; uniqueness across people is the store's unique
/// index's job.</summary>
public sealed record IdentityLinked(
    string Provider,
    string Subject,
    DateTimeOffset At) : PersonEvent;

/// <summary>System-wide authority; the Contest Director's falls under Organiser. Who may enter
/// a score is per-competition capture policy, never this.</summary>
public enum PersonRole { Competitor, Organiser }

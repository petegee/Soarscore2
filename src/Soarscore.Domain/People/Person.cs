// Anyone known to the system. Deliberately free of contest data: Competitor records refer
// to a Person by id and own nothing here in return.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Soarscore.Domain.People;

/// <summary><see cref="IParsable{TSelf}"/> lets Minimal API <c>[AsParameters]</c> records
/// bind this straight from the query string.</summary>
public readonly record struct PersonId(Guid Value) : IParsable<PersonId>
{
    public static PersonId New() => new(Guid.CreateVersion7());

    public static PersonId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out PersonId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new PersonId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>Email is stored lowercase and unique system-wide; uniqueness is enforced by the
/// store's unique index, not here.</summary>
public sealed record ContactDetails
{
    public required string Email { get; init; }

    public string? Phone { get; init; }

    public string? HomeCity { get; init; }
}

public sealed record ClubAffiliation
{
    public required string ClubName { get; init; }

    public string? MembershipNumber { get; init; }
}

/// <summary>One identity-provider account bound to exactly one Person, who may hold several.
/// The store's unique index enforces one person per link.</summary>
public sealed record IdentityLink(string Provider, string Subject);

/// <summary>The aggregate root: person data, system-wide roles and identity links, nothing
/// from any contest. Never deleted, so every change event requires a current instance.</summary>
public sealed record Person
{
    public required PersonId Id { get; init; }

    public required string Name { get; init; }

    public required ContactDetails Contact { get; init; }

    public ClubAffiliation? Club { get; init; }

    public ImmutableHashSet<PersonRole> Roles { get; init; } = [];

    public ImmutableArray<IdentityLink> Identities { get; init; } = [];

    /// <summary>The creation event. Every stream begins with exactly one of these.</summary>
    public static Person Create(PersonRegistered @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return new()
        {
            Id = @event.Id,
            Name = @event.Name,
            Contact = @event.Contact,
            Club = @event.Club,
        };
    }

    // One overload per non-creation event; Marten's conventional-method discovery matches on these.
    public Person Apply(ContactDetailsChanged @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Contact = @event.Contact };
    }

    public Person Apply(ClubAffiliationChanged @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Club = @event.Club };
    }

    public Person Apply(PersonRenamed @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Name = @event.Name };
    }

    public Person Apply(RoleGranted @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Roles = Roles.Add(@event.Role) };
    }

    public Person Apply(RoleRevoked @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { Roles = Roles.Remove(@event.Role) };
    }

    // A replayed IdentityLinked folds to no change rather than a second identical link.
    public Person Apply(IdentityLinked @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        var link = new IdentityLink(NormaliseProvider(@event.Provider), @event.Subject);
        return Identities.Contains(link) ? this : this with { Identities = Identities.Add(link) };
    }

    /// <summary>Generic replay over the closed event union; Marten calls the typed overloads.</summary>
    public static Person Apply(Person? current, PersonEvent @event) =>
        @event switch
        {
            PersonRegistered registered => Create(registered),
            ContactDetailsChanged e => Require(current, e).Apply(e),
            ClubAffiliationChanged e => Require(current, e).Apply(e),
            PersonRenamed e => Require(current, e).Apply(e),
            RoleGranted e => Require(current, e).Apply(e),
            RoleRevoked e => Require(current, e).Apply(e),
            IdentityLinked e => Require(current, e).Apply(e),
            _ => throw new ArgumentException($"Unknown PersonEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static Person Require(Person? current, PersonEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} folded with no current projection — a change event can never be first in the stream.", nameof(@event));

    // Decides return the event without mutating or appending. Email uniqueness is the unique
    // index's job, not checked here.

    public static Result<PersonRegistered> Register(
        PersonId id, string name, ContactDetails contact, ClubAffiliation? club, DateTimeOffset at)
    {
        var defect = ValidateName(name) ?? ValidateContact(contact);
        return defect is not null
            ? Result<PersonRegistered>.Failure(defect.Code, defect.Message)
            : Result<PersonRegistered>.Success(new PersonRegistered(id, name, Normalised(contact), club, at));
    }

    public static Result<PersonRenamed> Rename(string name, DateTimeOffset at)
    {
        var defect = ValidateName(name);
        return defect is not null
            ? Result<PersonRenamed>.Failure(defect.Code, defect.Message)
            : Result<PersonRenamed>.Success(new PersonRenamed(name, at));
    }

    public static Result<ContactDetailsChanged> ChangeContactDetails(ContactDetails contact, DateTimeOffset at)
    {
        var defect = ValidateContact(contact);
        return defect is not null
            ? Result<ContactDetailsChanged>.Failure(defect.Code, defect.Message)
            : Result<ContactDetailsChanged>.Success(new ContactDetailsChanged(Normalised(contact), at));
    }

    public static Result<ClubAffiliationChanged> ChangeClubAffiliation(ClubAffiliation? club, DateTimeOffset at) =>
        Result<ClubAffiliationChanged>.Success(new ClubAffiliationChanged(club, at));

    // (Provider, Subject) uniqueness across people is the store's unique index's job; a decide
    // can only refuse a link this person already holds.
    public Result<RoleGranted> GrantRole(PersonRole role, DateTimeOffset at) =>
        Roles.Contains(role)
            ? Result<RoleGranted>.Failure("person.roleAlreadyHeld", $"The {role} role is already held.")
            : Result<RoleGranted>.Success(new RoleGranted(role, at));

    public Result<RoleRevoked> RevokeRole(PersonRole role, DateTimeOffset at) =>
        Roles.Contains(role)
            ? Result<RoleRevoked>.Success(new RoleRevoked(role, at))
            : Result<RoleRevoked>.Failure("person.roleNotHeld", $"The {role} role is not held.");

    public Result<IdentityLinked> LinkIdentity(string? provider, string? subject, DateTimeOffset at)
    {
        // Lowercase the provider as sign-in resolution does, or a case variant becomes a second,
        // unresolvable identity row.
        provider = NormaliseProvider(provider ?? string.Empty);
        var defect = ValidateIdentityLink(provider, subject);
        if (defect is not null)
        {
            return Result<IdentityLinked>.Failure(defect.Code, defect.Message);
        }

        return Identities.Contains(new IdentityLink(provider, subject!))
            ? Result<IdentityLinked>.Failure(
                "person.identityAlreadyLinked", "This identity is already linked to this person.")
            : Result<IdentityLinked>.Success(new IdentityLinked(provider, subject!, at));
    }

    // CA1308 is deliberate: identity links are stored and matched as lowercase on both write and
    // read, and no security decision rests on casing.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Identity provider names are stored and matched lowercase on both write and read sides (identity-link resolution is exact-string); uppercasing would break matching against stored identities.")]
    private static string NormaliseProvider(string provider) => provider.ToLowerInvariant();

    private static ContactDetails Normalised(ContactDetails contact)
    {
        ArgumentNullException.ThrowIfNull(contact);
        return contact with { Email = NormaliseEmail(contact.Email) };
    }

    /// <summary>The canonical, case-insensitive form of an email address used for storage and lookup.</summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Emails are stored and matched lowercase on both write and read sides; uppercasing would break matching against stored values.")]
    public static string NormaliseEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.ToLowerInvariant();
    }

    private static Defect? ValidateName(string name) =>
        string.IsNullOrWhiteSpace(name)
            ? new Defect("person.name.blank", "$.name", "Name must not be blank.")
            : null;

    // Null can arrive despite the annotation: a request omitting "contact" binds null.
    private static Defect? ValidateContact(ContactDetails? contact)
    {
        if (contact is null)
        {
            return new Defect("person.contact.missing", "$.contact", "Contact details are required.");
        }

        return IsPlausibleEmail(contact.Email)
            ? null
            : new Defect("person.email.invalid", "$.contact.email", "Email must be non-blank and structurally plausible.");
    }

    // Nulls can arrive despite the annotations: a request omitting these binds null.
    private static Defect? ValidateIdentityLink(string? provider, string? subject) =>
        string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(subject)
            ? new Defect("person.identity.blank", "$.identity", "Provider and subject must not be blank.")
            : null;

    /// <summary>Deliberately loose shape check, not RFC 5322: only the shape of an email can be
    /// checked here, never whether it is real.</summary>
    private static bool IsPlausibleEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var parts = email.Split('@');
        return parts.Length == 2
            && parts[0].Length > 0
            && parts[1].Contains('.', StringComparison.Ordinal)
            && !parts[1].StartsWith('.')
            && !parts[1].EndsWith('.');
    }
}

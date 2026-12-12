// The kind of principal behind an append, recorded as an event header. Not a domain concept:
// no fold or decide reads it.

using Soarscore.Domain.People;

namespace Soarscore.Application.Auth;

/// <summary>What kind of principal caused an append. Not a domain concept —
/// store provenance (see LADR-0001 §9).</summary>
public enum ActorKind { Anonymous, Person, Machine, System }

/// <summary>
/// The acting identity for one append, recorded as an event header, never in a payload.
/// </summary>
public sealed record Actor(
    ActorKind Kind,
    PersonId? PersonId,
    string? Provider,
    string? Subject)
{
    public static Actor Anonymous { get; } = new(ActorKind.Anonymous, null, null, null);
    public static Actor System { get; } = new(ActorKind.System, null, null, null);
    public static Actor Machine(string clientId) => new(ActorKind.Machine, null, "client-credentials", clientId);
    public static Actor ForPerson(PersonId? personId, string provider, string subject) =>
        new(ActorKind.Person, personId, provider, subject);
}

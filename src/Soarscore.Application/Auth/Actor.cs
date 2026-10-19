// The actor value — kanban/completed/event-actor-attribution.md §Design,
// WI-2. What kind of principal caused an append, recorded as store provenance
// (an event header) rather than a field of any domain event. It is not a
// domain concept: nothing in Soarscore.Domain references it, no fold or Decide
// reads it, and it is defined by the port and LADR-0001 §9 rather than by the
// glossary.

using Soarscore.Domain.People;

namespace Soarscore.Application.Auth;

/// <summary>What kind of principal caused an append. Not a domain concept —
/// store provenance (see LADR-0001 §9).</summary>
public enum ActorKind { Anonymous, Person, Machine, System }

/// <summary>
/// The acting identity accompanying one append. Recorded as a header on the
/// event, never inside a payload. Identifiers are whatever the principal
/// actually has; nothing is invented for system/anonymous.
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

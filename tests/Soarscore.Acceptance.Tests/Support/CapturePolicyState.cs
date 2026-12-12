// Scenario state shared across Binding classes via context injection, since Reqnroll instantiates each class per scenario.
// PersonIds resolve by idempotent link-sign-in on first need, so every feature resolves the same person.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;

namespace Soarscore.Acceptance.Tests.Support;

public sealed class CapturePolicyState
{
    public CompetitionId CompetitionId { get; set; }

    public IReadOnlyList<CompetitorId> Competitors { get; set; } = [];

    public EntryId EntryId { get; set; }

    /// <summary>
    /// A second entry belonging to another competitor: the cross-entry target the own-mode scenarios capture against.
    /// </summary>
    public EntryId OtherEntryId { get; set; }

    /// <summary>
    /// The reflight-role entry Tama opens for their own competitor, proving any own entry (any role) is allowed.
    /// </summary>
    public EntryId OwnEntryId { get; set; }

    /// <summary>Persona slug → PersonId, resolved by idempotent link-sign-in.</summary>
    public IDictionary<string, PersonId> PersonIds { get; } = new Dictionary<string, PersonId>();

    /// <summary>The machine actor's person, once Pete has bound it (D12).</summary>
    public PersonId? MachinePersonId { get; set; }

    /// <summary>
    /// The most recent raw response, shared so a When in IntegrationsSteps and its Then in CapturePolicySteps see one state.
    /// </summary>
    public HttpResponseMessage? LastResponse { get; set; }

    /// <summary>
    /// Every configure-capture-policy attempt posted raw (the never-existent and removed modes), whose refusals are compared.
    /// </summary>
    public IList<HttpResponseMessage> ConfigurationAttempts { get; } = [];
}

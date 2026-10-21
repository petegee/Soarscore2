// The pilot-group rows of the `people` read model — kanban/completed/pilot-groups.md
// WI-4, Gate G0′ Option A. Organiser-owned master data joining the `people`
// read model (the PersonIdentityRow LADR-0004 §D2 and CompetitionCompetitorRow
// precedents) — not a fifth read model, so LADR-0001 §3's four-model
// inventory stands extended on its `people` line, unamended.
//
// PilotGroupProjection.Apply is a plain function, portable if the store is
// ever swapped (LADR-0001 §4.3, PeopleProjection's precedent). The per-store
// Inline shims wrapping it are Infrastructure's concern (WI-6), not this
// project's. Member *names* are never denormalised here — a query handler
// joins them server-side via IPeopleQuery.FindByIdsAsync exactly the
// GetCompetitionRoster shape (fold stream → batch names → project Name only,
// never contact details or links).

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Queries.PilotGroups;

/// <summary>
/// The projected row for one pilot group. A read-side denormalisation of
/// <see cref="PilotGroup"/> — nothing here is authoritative; <c>GetPilotGroup</c>
/// resolves by folding the stream, never from this document.
/// </summary>
public sealed record PilotGroupSummary(
    PilotGroupId Id,
    PersonId Owner,
    string Name,
    IReadOnlyList<PersonId> Members);

public static class PilotGroupProjection
{
    /// <summary>
    /// Folds one <see cref="PilotGroupEvent"/> onto the current summary, or
    /// creates it from <see cref="PilotGroupCreated"/>. Mirrors
    /// <see cref="PilotGroup.Apply(PilotGroup?, PilotGroupEvent)"/>'s shape
    /// exactly — same non-null-current-for-a-change-event rule, same
    /// reasoning. Member events fold with the aggregate's set semantics (a
    /// duplicate add folds to no change — the decide's refusal, not the
    /// fold's); renames move only the name. <see cref="PilotGroupDeleted"/>
    /// returns null — the fold-level "row absent" signal while the stream
    /// keeps the history (the stream is the audit trail; the view forgets).
    /// Null alone removes nothing on either backend — that is WI-6's explicit
    /// per-store document delete, translating this signal.
    /// </summary>
    public static PilotGroupSummary? Apply(PilotGroupSummary? current, PilotGroupEvent @event) =>
        @event switch
        {
            PilotGroupCreated e => new PilotGroupSummary(e.Id, e.Owner, e.Name, e.Members),
            PilotGroupRenamed e => Require(current, e) with { Name = e.Name },
            PilotGroupMemberAdded e => Add(Require(current, e), e),
            PilotGroupMemberRemoved e => Remove(Require(current, e), e),
            PilotGroupDeleted e => Delete(Require(current, e)),
            _ => throw new ArgumentException($"Unknown PilotGroupEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static PilotGroupSummary Require(PilotGroupSummary? current, PilotGroupEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} projected with no current summary — a change event can never be first in the stream.", nameof(@event));

    private static PilotGroupSummary Add(PilotGroupSummary current, PilotGroupMemberAdded @event) =>
        current.Members.Contains(@event.PersonRef)
            ? current
            : current with { Members = [.. current.Members, @event.PersonRef] };

    private static PilotGroupSummary Remove(PilotGroupSummary current, PilotGroupMemberRemoved @event) =>
        current with { Members = [.. current.Members.Where(m => m != @event.PersonRef)] };

    [SuppressMessage("Major Code Smell", "S1172:Unused method parameters should be removed",
        Justification = "Taking the required summary keeps Require() on the delete path: a delete can never be the first event")]
    private static PilotGroupSummary? Delete(PilotGroupSummary _) => null;
}

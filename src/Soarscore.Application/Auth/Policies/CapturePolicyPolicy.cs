// authentication-and-authorisation.md WI-5 — the capture path's policy (the
// §Per-command policy table's C kind): OpenEntry and the three entry-scoped
// capture commands. The evaluation is D10's eight steps, IN ORDER (first match
// wins) — the order is load-bearing: the organiser pass precedes every
// read-model read, so an organiser never pays for one; the unlinked deny
// precedes the competitor lookup, so a nobody never pays for one either.
//
// NFR-4 is why this policy is shaped the way it is: it reads ONLY competition
// configuration (the policy itself plus competitor membership — a withdrawal
// flipping auth is the accepted configuration change, recorded in D10) and
// coordinates (the EntrySummary row's CompetitorRef, already loaded to
// resolve the entry-scoped competition and reused, never re-read) — never
// task-round state, never what has been captured — so a capture's
// authorisation is invariant under the order captures arrive. WI-10 pins that
// as a property.
//
// Two deliberate non-denials:
//   • entry not found ⇒ ALLOW THROUGH. The handler's stream load produces the
//     authoritative *.notFound; the policy must never invent a 404 for an
//     EntryRef it resolved through the index (IEntryQuery.cs's single-key
//     note: when entryRef is supplied, competitionRef is not applied — the
//     pipeline, which does not yet know the entry's competition, passes
//     default and reads CompetitionRef off the returned row).
//   • competition with no configured policy ⇒ evaluates as OrganisersOnly
//     (D10: the safe default, today's single-operator behaviour). A missing
//     competition row reads the same way and denies; the handler's
//     competition.notFound is still reachable for the Organiser half.
//
// Fail-closed (same stance as the pipeline's table miss): a capture command
// implementing neither scope marker, or a missing read-model port, is a
// wiring bug and denies with auth.policyMissing rather than guessing.

using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed partial class CapturePolicyPolicy : ICommandPolicy
{
    public async Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(services);

        // D10 step 1 — not authenticated (401).
        if (!user.IsAuthenticated)
        {
            return AuthzOutcome.Deny("auth.notAuthenticated", "An authenticated principal is required to enter scores.");
        }

        // D10 step 2 — the organiser can always enter scores ("organisers can
        // do everything", trust model), whatever the competition's policy says.
        if (user.HasRole(PersonRole.Organiser))
        {
            return AuthzOutcome.Allow();
        }

        // Resolve the competition the capture addresses: competition-scoped
        // commands carry it; entry-scoped commands resolve it through the entry
        // index, retaining the row so OwnEntryOnly reuses its CompetitorRef.
        var (scopeDenied, competitionRef, entryRow) = await ResolveCaptureScopeAsync(command, services, ct);
        if (scopeDenied is { } denied)
        {
            return denied;
        }

        // Non-null once the scope resolved without a denial.
        var competitionId = competitionRef!.Value;

        if (services.GetService(typeof(ICompetitionsQuery)) is not ICompetitionsQuery competitionsQuery)
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                "The capture policy could not read the competition's policy — no ICompetitionsQuery is registered; the pipeline fails closed.");
        }

        var policy = await competitionsQuery.FindCapturePolicyAsync(competitionId, ct);

        // D10 step 3 — OrganisersOnly denies (and so does "no configured
        // policy": the safe default, today's single-operator behaviour).
        if (policy is null || policy.Mode == CapturePolicyMode.OrganisersOnly)
        {
            return AuthzOutcome.Deny("auth.capturePolicy.denied", "This competition's capture policy reserves score entry for organisers.");
        }

        // D10 step 4 — an unlinked identity is nobody: authenticated at the
        // IdP but linked to no person, so no mode beyond OrganisersOnly can
        // speak for it.
        if (user.PersonId is not { } personId)
        {
            return AuthzOutcome.Deny(
                "auth.capturePolicy.denied",
                "Score entry for this competition is limited to known people — this signed-in identity is not linked to a person yet.");
        }

        // D10 step 5 — any registered person.
        if (policy.Mode == CapturePolicyMode.AnyRegisteredPerson)
        {
            return AuthzOutcome.Allow();
        }

        // D10 step 6 — the allow-list: allow iff the acting PersonId is on it.
        if (policy.Mode == CapturePolicyMode.AllowList)
        {
            return policy.Capturers.Contains(personId)
                ? AuthzOutcome.Allow()
                : AuthzOutcome.Deny("auth.capturePolicy.denied", "This competition's capture policy does not allow-list this person to enter scores.");
        }

        // D10 steps 7–8 — the competitor modes.
        if (policy.Mode is CapturePolicyMode.CompetitorsOnly or CapturePolicyMode.OwnEntryOnly)
        {
            return await EvaluateCompetitorModeAsync(
                command, policy, competitionsQuery, competitionId, personId, entryRow, ct);
        }

        // Unrecognised mode (a future CapturePolicyMode value this policy does
        // not know yet): deny rather than guess — the safe default, as step 3.
        return AuthzOutcome.Deny(
            "auth.capturePolicy.denied",
            "This competition's capture policy is not one this service recognises; score entry is refused.");
    }
}

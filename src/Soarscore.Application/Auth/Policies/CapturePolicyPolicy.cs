// First match wins; organiser and unlinked denials come before any read-model read so neither pays for one.
// Reads only configuration, never captured scores, so authorisation is invariant under capture order.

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

        // Competition-scoped commands carry the competition; entry-scoped ones resolve it via the entry index,
        // keeping the row so OwnEntryOnly reuses its CompetitorRef.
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

        // An unlinked identity is authenticated but linked to no person, so no mode beyond OrganisersOnly can allow it.
        if (user.PersonId is not { } personId)
        {
            return AuthzOutcome.Deny(
                "auth.capturePolicy.denied",
                "Score entry for this competition is limited to known people — this signed-in identity is not linked to a person yet.");
        }

        // D10 step 5 — the allow-list: allow iff the acting PersonId is on it.
        if (policy.Mode == CapturePolicyMode.AllowList)
        {
            return policy.Capturers.Contains(personId)
                ? AuthzOutcome.Allow()
                : AuthzOutcome.Deny("auth.capturePolicy.denied", "This competition's capture policy does not allow-list this person to enter scores.");
        }

        // D10 steps 6–7 — the competitor modes.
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

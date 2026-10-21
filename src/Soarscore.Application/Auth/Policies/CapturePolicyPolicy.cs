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

using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed class CapturePolicyPolicy : ICommandPolicy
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
        // commands carry it; entry-scoped commands resolve it through the
        // entry index. The row is retained: OwnEntryOnly (D10 step 8) reuses
        // its CompetitorRef for entry binding — no second query.
        CompetitionId? competitionRef;
        EntrySummary? entryRow = null;
        if (command is ICompetitionScopedCommand competitionScoped)
        {
            competitionRef = competitionScoped.CompetitionRef;
        }
        else if (command is IEntryScopedCommand entryScoped)
        {
            if (services.GetService(typeof(IEntryQuery)) is not IEntryQuery entryQuery)
            {
                return AuthzOutcome.Deny(
                    "auth.policyMissing",
                    "The capture policy could not read the entry index — no IEntryQuery is registered; the pipeline fails closed.");
            }

            // The middle filters are mandatory parameters (no defaults —
            // "every filter, all optional" is about meaning, not C# defaults),
            // so the single-key lookup passes them null positionally and
            // names only entryRef.
            var matches = await entryQuery.FindAsync(
                competitionRef: default, phaseOrdinal: null, roundOrdinal: null, taskRoundOrdinal: null,
                groupRef: null, competitorRef: null, cancellationToken: ct, entryRef: entryScoped.EntryRef);

            // Entry not found ⇒ allow through: the handler's stream load is the
            // authoritative *.notFound, never a policy-invented 404.
            if (matches.Count == 0)
            {
                return AuthzOutcome.Allow();
            }

            competitionRef = matches[0].CompetitionRef;
            entryRow = matches[0];
        }
        else
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                $"{command.GetType().Name} is mapped to the capture policy but carries neither a competition scope nor an entry scope; the pipeline fails closed.");
        }

        if (services.GetService(typeof(ICompetitionsQuery)) is not ICompetitionsQuery competitionsQuery)
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                "The capture policy could not read the competition's policy — no ICompetitionsQuery is registered; the pipeline fails closed.");
        }

        var policy = await competitionsQuery.FindCapturePolicyAsync(competitionRef.Value, ct);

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

        // D10 steps 7–8 — the competitor modes (ss_capture-policy-modes.md):
        // both start from the same competitor gate — the caller's standing in
        // this competition via FindCompetitorForPersonAsync (read-model-only,
        // the same ICompetitionsQuery port as the policy read above, so no
        // new missing-port shape). Missing (holds no competitor) or withdrawn
        // denies with auth.capturePolicy.denied — a no-competitor caller may
        // not open entries for anyone either (Decision 5: denies regardless
        // of whose competitorRef is in the body, so no probing/ghost opens).
        if (policy.Mode == CapturePolicyMode.CompetitorsOnly || policy.Mode == CapturePolicyMode.OwnEntryOnly)
        {
            var standing = await competitionsQuery.FindCompetitorForPersonAsync(competitionRef.Value, personId, ct);
            if (standing is null || standing.WithdrawnAt is not null)
            {
                return AuthzOutcome.Deny(
                    "auth.capturePolicy.denied",
                    "This competition only allows its competitors to enter scores — this person holds no live competitor entry here.");
            }

            // D10 step 7 — CompetitorsOnly: the gate above is the whole check;
            // any live competitor may enter scores for anyone.
            if (policy.Mode == CapturePolicyMode.CompetitorsOnly)
            {
                return AuthzOutcome.Allow();
            }

            // D10 step 8 — OwnEntryOnly: the gate above, plus entry binding —
            // the caller may open, capture and amend only entries of their own
            // competitor, whatever the entry's role (Decision 3: any own
            // entry, so make-ups keep working).
            if (command is OpenEntry openEntry)
            {
                return openEntry.CompetitorRef == standing.CompetitorRef
                    ? AuthzOutcome.Allow()
                    : AuthzOutcome.Deny(
                        "auth.capturePolicy.notOwnEntry",
                        "This competition only allows a competitor to enter scores for their own entry.");
            }

            if (entryRow is not null)
            {
                return entryRow.CompetitorRef == standing.CompetitorRef
                    ? AuthzOutcome.Allow()
                    : AuthzOutcome.Deny(
                        "auth.capturePolicy.notOwnEntry",
                        "This competition only allows a competitor to enter scores for their own entry.");
            }

            // A competition-scoped capture command that is not OpenEntry, or
            // an entry-scoped one with no retained row, is a wiring surprise
            // the binding cannot evaluate — fail closed like the scope arms
            // above.
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                $"{command.GetType().Name} is mapped to the capture policy but its entry binding cannot be evaluated; the pipeline fails closed.");
        }

        // Unrecognised mode (a future CapturePolicyMode value this policy does
        // not know yet): deny rather than guess — the safe default, as step 3.
        return AuthzOutcome.Deny(
            "auth.capturePolicy.denied",
            "This competition's capture policy is not one this service recognises; score entry is refused.");
    }
}

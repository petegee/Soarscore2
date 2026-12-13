using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed partial class CapturePolicyPolicy
{
    // Resolves the competition a capture addresses, keeping the row for entry-scoped commands. An unknown entry
    // is allowed through: the handler's stream load is the authoritative notFound.
    private static async Task<(AuthzOutcome? Denied, CompetitionId? CompetitionRef, EntrySummary? EntryRow)> ResolveCaptureScopeAsync(
        object command, IServiceProvider services, CancellationToken ct)
    {
        if (command is ICompetitionScopedCommand competitionScoped)
        {
            return (null, competitionScoped.CompetitionRef, null);
        }

        if (command is IEntryScopedCommand entryScoped)
        {
            if (services.GetService(typeof(IEntryQuery)) is not IEntryQuery entryQuery)
            {
                return (
                    AuthzOutcome.Deny(
                        "auth.policyMissing",
                        "The capture policy could not read the entry index — no IEntryQuery is registered; the pipeline fails closed."),
                    null,
                    null);
            }

            // The middle filters are mandatory parameters, so the single-key
            // lookup passes them null positionally and names only entryRef.
            var matches = await entryQuery.FindAsync(
                competitionRef: default, phaseOrdinal: null, roundOrdinal: null, taskRoundOrdinal: null,
                groupRef: null, competitorRef: null, cancellationToken: ct, entryRef: entryScoped.EntryRef);

            if (matches.Count == 0)
            {
                return (AuthzOutcome.Allow(), null, null);
            }

            return (null, matches[0].CompetitionRef, matches[0]);
        }

        return (
            AuthzOutcome.Deny(
                "auth.policyMissing",
                $"{command.GetType().Name} is mapped to the capture policy but carries neither a competition scope nor an entry scope; the pipeline fails closed."),
            null,
            null);
    }

    // Both competitor modes share a gate: the caller must be a live (not withdrawn) competitor here.
    // CompetitorsOnly then allows anyone; OwnEntryOnly binds the entry to the caller's own competitor.
    private static async Task<AuthzOutcome> EvaluateCompetitorModeAsync(
        object command,
        CapturePolicy policy,
        ICompetitionsQuery competitionsQuery,
        CompetitionId competitionRef,
        PersonId personId,
        EntrySummary? entryRow,
        CancellationToken ct)
    {
        var standing = await competitionsQuery.FindCompetitorForPersonAsync(competitionRef, personId, ct);
        if (standing is null || standing.WithdrawnAt is not null)
        {
            return AuthzOutcome.Deny(
                "auth.capturePolicy.denied",
                "This competition only allows its competitors to enter scores — this person holds no live competitor entry here.");
        }

        // CompetitorsOnly: the gate above is the whole check; any live competitor
        // may enter scores for anyone.
        if (policy.Mode == CapturePolicyMode.CompetitorsOnly)
        {
            return AuthzOutcome.Allow();
        }

        // OwnEntryOnly: the gate above, plus entry binding — the caller may open,
        // capture and amend only entries of their own competitor.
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

        // A scope the binding cannot evaluate (not OpenEntry, or an entry-scoped command with no retained row)
        // is a wiring surprise: fail closed.
        return AuthzOutcome.Deny(
            "auth.policyMissing",
            $"{command.GetType().Name} is mapped to the capture policy but its entry binding cannot be evaluated; the pipeline fails closed.");
    }
}

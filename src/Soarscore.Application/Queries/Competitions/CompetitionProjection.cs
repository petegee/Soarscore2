// The `competitions` read model's fold, a plain function independent of the store.

using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

public static class CompetitionProjection
{
    /// <summary>
    /// Folds one event onto the summary. Only competition-scope <see cref="Finalised"/> moves state;
    /// unknown events pass through, since an inline projection must never throw on them.
    /// </summary>
    public static CompetitionSummary? Apply(CompetitionSummary? current, CompetitionEvent @event) =>
        @event switch
        {
            CompetitionCreated e => new CompetitionSummary(
                e.Id, e.Name, e.Location, e.StartDate, e.EndDate,
                e.AdoptedRules.Definition.Name, e.AdoptedRules.SourceClassId, "created",
                CapturePolicy: null,
                OrganiserRef: e.OrganiserRef),
            PhaseDrawn when current is not null => current with { State = "drawn" },
            // The summary mirrors the live phase's Draw.Status: accepted means the competition can begin.
            DrawAccepted when current is not null => current with { State = "accepted" },
            // Rejection removes the phase, so back to "created"; a finalised competition cannot be
            // rejected, as it has entries.
            DrawRejected when current is not null => current with { State = "created" },
            Finalised e when current is not null && e.Finalisation.Scope == FinalisationScope.Competition =>
                current with { State = "finalised" },
            // The policy rides the summary so it is read without a stream fold. Last wins, and a
            // mid-contest change never touches what has been entered (NFR-4).
            CapturePolicyConfigured e when current is not null => current with { CapturePolicy = e.Policy },
            _ => current,
        };
}

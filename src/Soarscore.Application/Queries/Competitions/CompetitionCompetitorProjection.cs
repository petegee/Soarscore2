// kanban/completed/ss_capture-policy-modes.md WI-1. The competitor-rows fold —
// the portable half of the jasperfx-shared-store-contracts.md WI-3 split
// (CompetitionProjection.cs is the same shape for CompetitionSummary):
// a plain static function over the two field events, taking the competition
// from the stream (CompetitorRegistered carries the Competitor but no
// competition ref — the shim supplies `new CompetitionId(e.StreamId)`, the
// PersonIdentityProjection.Apply precedent for stream-derived keys).
//
// The default arm is pass-through (`_ => current`), CompetitionProjection's
// tolerance rather than PeopleProjection's throw: a real competition stream
// carries dozens of event types these rows do not fold, and a withdrawal for
// an unknown row is tolerated as null (unreachable through the decide —
// WithdrawCompetitor refuses unknown competitors — but a projection must
// never throw on a state the log cannot actually be in).

using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

public static class CompetitionCompetitorProjection
{
    public static CompetitionCompetitorRow? Apply(
        CompetitionCompetitorRow? current, CompetitionEvent @event, CompetitionId competitionRef) =>
        @event switch
        {
            // Minted unconditionally from the registration — the row's content
            // is a pure function of the event and the stream, the
            // PersonIdentityRowDocument.From precedent. A duplicate registration
            // for an already-rowed competitor keeps the row (including a
            // recorded withdrawal): decide forbids re-registration, so a second
            // mint can only be a redelivery, never a new fact.
            CompetitorRegistered e when current is null => new CompetitionCompetitorRow(
                e.Competitor.Id, competitionRef, e.Competitor.PersonRef, WithdrawnAt: null),
            CompetitorRegistered => current,
            CompetitorWithdrawn e when current is not null && current.Id == e.CompetitorRef =>
                current with { WithdrawnAt = e.At },
            _ => current,
        };
}

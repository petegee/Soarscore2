// Competitor rows fold. Other events pass through and an unknown withdrawal is null: a
// projection must never throw.

using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

public static class CompetitionCompetitorProjection
{
    public static CompetitionCompetitorRow? Apply(
        CompetitionCompetitorRow? current, CompetitionEvent @event, CompetitionId competitionRef) =>
        @event switch
        {
            // A repeat registration can only be redelivery, so keep the existing row, withdrawal included.
            CompetitorRegistered e when current is null => new CompetitionCompetitorRow(
                e.Competitor.Id, competitionRef, e.Competitor.PersonRef, WithdrawnAt: null),
            CompetitorRegistered => current,
            CompetitorWithdrawn e when current is not null && current.Id == e.CompetitorRef =>
                current with { WithdrawnAt = e.At },
            _ => current,
        };
}

// Names for any authenticated caller, from this one read: display name only, never contact
// details, club or identity links. A missing person shows as "competitor #n".

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// One fielded pilot; the name is the only person-sourced field.
/// </summary>
public sealed record CompetitionRosterEntry(
    CompetitorId CompetitorRef,
    int CompetitorNumber,
    string Name,
    bool Withdrawn);

/// <summary>The GET /competition-roster response shape, ordered by CompetitorNumber asc.</summary>
public sealed record CompetitionRosterView(
    CompetitionId CompetitionRef,
    ImmutableArray<CompetitionRosterEntry> Entries);

public readonly record struct GetCompetitionRoster(CompetitionId CompetitionRef) : IQuery<CompetitionRosterView>;

public sealed class GetCompetitionRosterHandler(IEventStore eventStore, IPeopleQuery peopleQuery)
    : IQueryHandler<GetCompetitionRoster, CompetitionRosterView>
{
    public async Task<Result<CompetitionRosterView>> HandleAsync(
        GetCompetitionRoster query, CancellationToken cancellationToken)
    {
        var loaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionRosterView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var competition = loaded.Value.Competition;

        var namesByPerson = (await peopleQuery.FindByIdsAsync(
                [.. competition.Competitors.Select(c => c.PersonRef)], cancellationToken))
            .ToDictionary(p => p.Id, p => p.Name);

        var entries = competition.Competitors
            .OrderBy(c => c.CompetitorNumber)
            .Select(c => new CompetitionRosterEntry(
                c.Id,
                c.CompetitorNumber,
                namesByPerson.TryGetValue(c.PersonRef, out var name)
                    ? name
                    : string.Create(CultureInfo.InvariantCulture, $"competitor #{c.CompetitorNumber}"),
                c.WithdrawnAt is not null))
            .ToImmutableArray();

        return Result<CompetitionRosterView>.Success(new CompetitionRosterView(query.CompetitionRef, entries));
    }
}

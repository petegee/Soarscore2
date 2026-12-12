// Team standings, derived from the same scoring path as the individual result. Declared results
// come from the latest finalisation and never change: later corrections show as divergence.

using System.Collections.Immutable;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Scoring;

/// <summary><see cref="Derived"/> is null when team classification is off or unconfigured;
/// <see cref="Declared"/> holds the latest competition finalisation's results, if any.</summary>
public sealed record TeamStandingsView(TeamClassificationResult? Derived, ImmutableArray<DeclaredTeamResult>? Declared);

public readonly record struct ScoreTeamStandings(CompetitionId CompetitionRef) : IQuery<TeamStandingsView>;

public sealed class ScoreTeamStandingsHandler(IEventStore eventStore, IEntryQuery entryQuery)
    : IQueryHandler<ScoreTeamStandings, TeamStandingsView>
{
    public async Task<Result<TeamStandingsView>> HandleAsync(
        ScoreTeamStandings query, CancellationToken cancellationToken)
    {
        var competitionLoaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (competitionLoaded.IsFailure)
        {
            return Result<TeamStandingsView>.Failure(
                competitionLoaded.Code!, competitionLoaded.Message!, competitionLoaded.Defects);
        }

        var competition = competitionLoaded.Value.Competition;

        // Read declared results first: they are frozen, so a finalisation still shows when the
        // classification has since been disabled.
        var declared = competition.Finalisations
            .LastOrDefault(f => f.Scope == FinalisationScope.Competition)
            ?.DeclaredTeamResults;

        // Disabled or unconfigured is a state, never a failure. Nothing here gates on scores existing.
        if (competition.TeamClassification is not { Enabled: true })
        {
            return Result<TeamStandingsView>.Success(new TeamStandingsView(Derived: null, Declared: declared));
        }

        var entriesLoaded = await EntryCollector.CollectAsync(eventStore, entryQuery, query.CompetitionRef, cancellationToken);
        if (entriesLoaded.IsFailure)
        {
            return Result<TeamStandingsView>.Failure(
                entriesLoaded.Code!, entriesLoaded.Message!, entriesLoaded.Defects);
        }

        var scored = ScoringService.ScoreCompetition(
            competition, entriesLoaded.Value,
            // Declared instruments compose with the class table; none declared means distances only.
            competition.DeclaredInstruments?.Instruments ?? []);
        if (scored.IsFailure)
        {
            return Result<TeamStandingsView>.Failure(scored.Code!, scored.Message!, scored.Defects);
        }

        var classified = TeamClassificationEngine.Classify(
            scored.Value,
            competition.ScoringTeams,
            competition.ScoringTeamMemberships,
            competition.TeamClassification);
        if (classified.IsFailure)
        {
            return Result<TeamStandingsView>.Failure(classified.Code!, classified.Message!, classified.Defects);
        }

        return Result<TeamStandingsView>.Success(new TeamStandingsView(classified.Value, declared));
    }
}

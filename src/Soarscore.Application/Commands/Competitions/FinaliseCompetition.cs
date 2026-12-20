// Declared results freeze the leaderboard (and team standings) at declaration, so score
// before the decide; scoring failures keep their own codes.

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Competition-scope finalisation only: there is no later phase to promote into.
/// </summary>
public sealed record FinaliseCompetition(
    CompetitionId CompetitionRef,
    string By,
    string? BelowMinimumReason = null) : ICommand<CompetitionId>;

public sealed class FinaliseCompetitionHandler(IEventStore eventStore, IEntryQuery entryQuery, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<FinaliseCompetition, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(FinaliseCompetition command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var entriesLoaded = await EntryCollector.CollectAsync(
            eventStore, entryQuery, command.CompetitionRef, cancellationToken);
        if (entriesLoaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(entriesLoaded.Code!, entriesLoaded.Message!, entriesLoaded.Defects);
        }

        var scored = ScoringService.ScoreCompetition(
            competition, entriesLoaded.Value,
            // The declared result freezes the composed scores, not the raw readings.
            competition.DeclaredInstruments?.Instruments ?? []);
        if (scored.IsFailure)
        {
            return Result<CompetitionId>.Failure(scored.Code!, scored.Message!, scored.Defects);
        }

        // Team standings at declaration, from the same engine as the standings query. Skipped when
        // disabled or unconfigured: the decide refuses team results then.
        var declaredTeamResults = ImmutableArray<DeclaredTeamResult>.Empty;

        if (competition.TeamClassification is { Enabled: true })
        {
            var classified = TeamClassificationEngine.Classify(
                scored.Value,
                competition.ScoringTeams,
                competition.ScoringTeamMemberships,
                competition.TeamClassification);
            if (classified.IsFailure)
            {
                return Result<CompetitionId>.Failure(classified.Code!, classified.Message!, classified.Defects);
            }

            declaredTeamResults = DeclaredTeamResultsOf(classified.Value);
        }

        var decision = competition.Finalise(
            DeclaredResultsOf(scored.Value), declaredTeamResults, command.By, clock.GetUtcNow(), command.BelowMinimumReason);
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);

        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(command.CompetitionRef);
    }

    /// <summary>
    /// Mirrors ScoreCompetitionHandler's mapping, so a declared result is always re-derivable.
    /// </summary>
    private static ImmutableArray<DeclaredResult> DeclaredResultsOf(CompetitionResult result) =>
        [.. result.Scores.Values
            .Select(s => new DeclaredResult
            {
                CompetitorRef = CompetitorId.Parse(s.CompetitorRef, null),
                Aggregate = s.Score,

                // 0 for a disqualified competitor, whom RankingEngine leaves out of placings; Placing is not
                // nullable and the scores are still recorded.
                Placing = result.Placings.GetValueOrDefault(s.CompetitorRef),

                // Always false, per decision 2: promotion is phase-scope
                // finalisation's job, and no second phase can be drawn yet.
                Promoted = false,
            })];

    /// <summary>
    /// Maps standings one to one so declared and derived can be diffed. Members is dropped: the
    /// declaration records what was counted.
    /// </summary>
    private static ImmutableArray<DeclaredTeamResult> DeclaredTeamResultsOf(TeamClassificationResult classification) =>
        [.. classification.Standings
            .Select(s => new DeclaredTeamResult
            {
                TeamRef = s.TeamRef,
                Name = s.Name,
                Total = s.Total,
                Placing = s.Placing,
                Contributors = [.. s.Contributors.Select(c => new DeclaredTeamContributor
                {
                    CompetitorRef = c.CompetitorRef,
                    Score = c.Score,
                    Placing = c.Placing,
                })],
                PlacingSum = s.PlacingSum,
                BestIndividualPlacing = s.BestIndividualPlacing,
            })];
}

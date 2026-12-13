// Each competitor's running total through every drawn round, so a results view never adds
// scores itself. Runs the same scoring pipeline as ScoreCompetitionHandler.

using System.Collections.Immutable;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Scoring;

/// <summary>One competitor's cumulative total through one drawn round.</summary>
public sealed record CompetitorRoundTotalView(int PhaseOrdinal, int RoundOrdinal, decimal Score);

/// <summary>One competitor's running totals, ordered by phase then round.</summary>
public sealed record CompetitorProgressView(
    CompetitorId CompetitorRef,
    ImmutableArray<CompetitorRoundTotalView> Rounds);

public sealed record CompetitionProgressView(ImmutableArray<CompetitorProgressView> Competitors);

public readonly record struct GetCompetitionProgress(CompetitionId CompetitionRef) : IQuery<CompetitionProgressView>;

public sealed class GetCompetitionProgressHandler(IEventStore eventStore, IEntryQuery entryQuery)
    : IQueryHandler<GetCompetitionProgress, CompetitionProgressView>
{
    public async Task<Result<CompetitionProgressView>> HandleAsync(
        GetCompetitionProgress query, CancellationToken cancellationToken)
    {
        var competitionLoaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (competitionLoaded.IsFailure)
        {
            return Result<CompetitionProgressView>.Failure(
                competitionLoaded.Code!, competitionLoaded.Message!, competitionLoaded.Defects);
        }

        var entriesLoaded = await EntryCollector.CollectAsync(eventStore, entryQuery, query.CompetitionRef, cancellationToken);
        if (entriesLoaded.IsFailure)
        {
            return Result<CompetitionProgressView>.Failure(
                entriesLoaded.Code!, entriesLoaded.Message!, entriesLoaded.Defects);
        }

        var scored = ScoringService.ScoreCompetition(
            competitionLoaded.Value.Competition, entriesLoaded.Value,
            // Declared instruments compose with the class table; none declared means distances only.
            competitionLoaded.Value.Competition.DeclaredInstruments?.Instruments ?? []);
        if (scored.IsFailure)
        {
            return Result<CompetitionProgressView>.Failure(scored.Code!, scored.Message!, scored.Defects);
        }

        return Result<CompetitionProgressView>.Success(MapProgress(scored.Value));
    }

    private static CompetitionProgressView MapProgress(CompetitionResult result)
    {
        var competitors = result.RoundTotals
            .Select(entry => new CompetitorProgressView(
                CompetitorId.Parse(entry.Key, null),
                [.. entry.Value.Select(total => new CompetitorRoundTotalView(
                    total.PhaseOrdinal, total.RoundOrdinal, total.Score))]))
            .ToImmutableArray();

        return new CompetitionProgressView(competitors);
    }
}

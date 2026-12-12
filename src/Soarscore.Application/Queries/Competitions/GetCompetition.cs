// Folds the stream, never the read model; co-occurrence is derived here on read, not stored.

using System.Collections.Immutable;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>The GET /competition response shape: the folded aggregate plus a read-only derivation over it.</summary>
public sealed record CompetitionView(Competition Competition, ImmutableArray<PairwiseCoOccurrenceEntry> PairwiseCoOccurrence);

public readonly record struct GetCompetition(CompetitionId Id) : IQuery<CompetitionView>;

public sealed class GetCompetitionHandler(IEventStore eventStore) : IQueryHandler<GetCompetition, CompetitionView>
{
    public async Task<Result<CompetitionView>> HandleAsync(GetCompetition query, CancellationToken cancellationToken)
    {
        var loaded = await CompetitionLoader.LoadAsync(eventStore, query.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var competition = loaded.Value.Competition;

        // Flattened across every phase, not just Phases[0], so a fly-off draw needs no change.
        var rounds = competition.Phases.SelectMany(p => p.Rounds).ToImmutableArray();
        var pairwiseCoOccurrence = PairwiseCoOccurrence.ComputeEntries(rounds);

        return Result<CompetitionView>.Success(new CompetitionView(competition, pairwiseCoOccurrence));
    }
}

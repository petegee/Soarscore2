// Read side of least-bad draws: protected pairs co-grouped in any live phase, derived and
// never stored, from the same pair set the draw used.

using System.Collections.Immutable;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>One protected pair found co-grouped — where it happened, and who is affected.</summary>
public sealed record DrawProtectionViolationView(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    int GroupOrdinal,
    // The pair, in ProtectedPair's canonical order (smaller id first).
    CompetitorId CompetitorA,
    CompetitorId CompetitorB);

/// <summary>The GET /draw-diagnostics response shape — empty when the live draw co-groups no protected pair.</summary>
public sealed record DrawProtectionDiagnosticsView(ImmutableArray<DrawProtectionViolationView> Violations);

public readonly record struct GetDrawProtectionDiagnostics(CompetitionId CompetitionRef)
    : IQuery<DrawProtectionDiagnosticsView>;

public sealed class GetDrawProtectionDiagnosticsHandler(IEventStore eventStore)
    : IQueryHandler<GetDrawProtectionDiagnostics, DrawProtectionDiagnosticsView>
{
    public async Task<Result<DrawProtectionDiagnosticsView>> HandleAsync(
        GetDrawProtectionDiagnostics query, CancellationToken cancellationToken)
    {
        var loaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<DrawProtectionDiagnosticsView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var competition = loaded.Value.Competition;
        var protectedPairs = DeriveProtectedPairs(competition);

        var violations =
            from phase in competition.Phases
            from round in phase.Rounds
            from taskRound in round.TaskRounds
            from drawGroup in taskRound.Groups
            from pair in drawGroup.CompetitorRefs.PairsOf()
            let protectedPair = new ProtectedPair(pair.First, pair.Second)
            where protectedPairs.Contains(protectedPair)
            select new DrawProtectionViolationView(
                phase.Ordinal, round.Ordinal, taskRound.Ordinal, drawGroup.Ordinal,
                protectedPair.A, protectedPair.B);

        return Result<DrawProtectionDiagnosticsView>.Success(
            new DrawProtectionDiagnosticsView([.. violations]));
    }

    /// <summary>
    /// Unordered pairs of live members across protection groups, mirroring the derivation the
    /// draw itself uses.
    /// </summary>
    private static ImmutableArray<ProtectedPair> DeriveProtectedPairs(Competition competition)
    {
        var live = competition.Competitors
            .Where(c => c.WithdrawnAt is null)
            .Select(c => c.Id)
            .ToHashSet();

        return
        [
            .. competition.ProtectionGroupMemberships
                .GroupBy(m => m.GroupRef)
                .SelectMany(g => g.Select(m => m.CompetitorRef).Where(live.Contains).ToArray().PairsOf())
                .Select(pair => new ProtectedPair(pair.First, pair.Second))
                .Distinct(),
        ];
    }
}

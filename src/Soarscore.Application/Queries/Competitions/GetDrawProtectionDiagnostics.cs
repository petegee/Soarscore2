// kanban/completed/teams-mvp.md WI-6. Owner decision 5's read side: the draw
// returns the least-bad draw (minimum protection violations) and the
// violations become visible here instead of blocking the draw — the CD accepts
// or rejects through the existing draw accept/reject path with this in hand.
//
// Purely derived, never stored: for every LIVE phase (Phases holds only live
// phases — a rejected draw's phase is removed, D2), per round/task-round/
// group, any protected pair co-grouped in that group is one diagnostic row.
// Generated and prescribed draws are read identically — Group.CompetitorRefs
// is all this query sees, never draw history (that stays deferred,
// kanban/deferred-decisions.md §Draw). The pair set mirrors
// Competition.DeriveProtectedPairs — the private helper DrawPhase feeds
// PhaseDraw — so the diagnostic is measured against exactly the protection the
// draw saw: protection membership is frozen once a phase exists (the
// addProtectionMember.drawExists gate), and withdrawn members can never appear
// in a drawn group anyway, so the live-member filter only keeps the set
// identical to the one the draw was built from.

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
    /// The same derivation Competition.DeriveProtectedPairs performs for the
    /// draw itself — union over protection groups of the unordered pairs of
    /// live (registered, not withdrawn) members, canonicalised by
    /// <see cref="ProtectedPair"/>'s constructor so plain set equality dedups
    /// whatever the group shapes overlap on. Deliberately duplicated in
    /// Application rather than widened on the aggregate: the aggregate exposes
    /// no read-surface helper today and this query is a pure read over its
    /// state.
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

// RankingEngine — kanban/completed/scoring-service-plan.md WI-8; the tie-break
// ladder per kanban/completed/tie-break-policy-in-class-definition.md.
//
// Produces final placings from per-competitor scores, handling finalRanking
// kinds and ties. Disqualified competitors are excluded from placings.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>One recorded resolution of a halted tie group: the directive and the places awarded.</summary>
public sealed record ResolvedTieBreakOutcome(
    TieBreakDirective Directive,
    ImmutableDictionary<string, int> PlacesByCompetitor);

/// <summary>
/// The tie-break context the rank stage reads: one phase's ordered directives
/// plus the figures the comparator rungs compare against. The only reachable
/// ranking today is Phases[0]'s (ScoringService's phase loop), so the
/// qualifying-positions map is always empty in production and every
/// <see cref="Soarscore.Domain.PublishedClassDefinition.QualifyingPosition"/> rung is
/// unreachable end-to-end (story D9) — the engine still implements it
/// generically, proven by tests that construct the context directly.
/// </summary>
/// <param name="Directives">The ranking phase's stated ladder, in order. Empty = the display ladder.</param>
/// <param name="QualifyingPositions">
/// CompetitorRef → the competitor's placing in the source phase's ranking, for
/// <see cref="Soarscore.Domain.PublishedClassDefinition.QualifyingPosition"/> rungs. Absent
/// entries cannot be separated on such a rung (the pair stays tied).
/// </param>
/// <param name="Outcomes">
/// Recorded resolutions for halted tie groups
/// (operational-tie-break-resolution story D4), oldest first — the LAST
/// matching outcome wins at lookup. Empty (the default) is structurally
/// today's path: every halted group surfaces as pending.
/// </param>
public sealed record TieBreakContext(
    ImmutableArray<TieBreakDirective> Directives,
    ImmutableDictionary<string, int> QualifyingPositions,
    ImmutableArray<ResolvedTieBreakOutcome> Outcomes = default)
{
    /// <summary>
    /// No stated policy: the class-agnostic display ladder (Score DESC,
    /// PreDropScore DESC) with nothing ever surfaced as pending.
    /// </summary>
    public static TieBreakContext Display { get; } =
        new([], []);
}

/// <summary>
/// Ranks competitors by final scores.
/// </summary>
public static partial class RankingEngine
{
    /// <summary>
    /// Rank competitors by final scores.
    /// </summary>
    /// <param name="scores">All competitors' final scores.</param>
    /// <param name="finalRanking">
    /// Determines how phases are combined for ranking.
    /// The orchestrator pre-computes scores according to this policy
    /// (LastPhaseReplaces swaps scores, SplitByPromotion splits lists).
    /// This method ranks what it receives.
    /// </param>
    /// <param name="promotion">Promotion rule, for SplitByPromotion context.</param>
    /// <param name="tieBreaks">
    /// The ranking phase's tie-break policy and its comparator figures. The
    /// empty policy (<see cref="TieBreakContext.Display"/>) is byte-identical
    /// to the pre-policy two-rung display ladder (Invariant T, clause 2).
    /// </param>
    public static CompetitionResult Rank(
        ImmutableArray<FinalCompetitorScore> scores,
        FinalRankingKind? finalRanking,
        PromotionRule? promotion,
        TieBreakContext tieBreaks)
    {
        ArgumentNullException.ThrowIfNull(tieBreaks);

        // 1. Remove disqualified competitors.
        var active = scores
            .Where(s => !s.Disqualified)
            .ToList();

        if (active.Count == 0)
        {
            return new CompetitionResult(
                Scores: scores.ToImmutableDictionary(s => s.CompetitorRef),
                Placings: []
            );
        }

        // 2. The ladder, and the ordering it implies.
        var ladder = RankLadder.Create(tieBreaks);
        var ranked = active
            .Order(Comparer<FinalCompetitorScore>.Create(ladder.Compare))
            .ToList();

        // 3. Assign placings with ties, surfacing any halted group as pending.
        var (placings, pending) = AssignPlacings(ranked, ladder);

        // Disqualified competitors get no placing (excluded from dictionary).
        return new CompetitionResult(
            Scores: scores.ToImmutableDictionary(s => s.CompetitorRef),
            Placings: placings.ToImmutableDictionary()
        )
        {
            PendingTieBreaks = pending,
        };
    }

    /// <summary>
    /// The ranking ladder for one phase: the comparator rungs before the halt,
    /// the halt itself, and the dormant comparator rungs after it. Owns the
    /// comparison logic, so the engine evaluates rungs generically and never
    /// branches on which class is being run.
    /// </summary>
    private sealed class RankLadder
    {
        public required TieBreakContext TieBreaks { get; init; }

        public required ImmutableArray<TieBreakDirective> Directives { get; init; }

        public required TieBreakDirective[] KeyRungs { get; init; }

        public required TieBreakDirective? Halt { get; init; }

        public required TieBreakDirective[] DormantRungs { get; init; }

        public static RankLadder Create(TieBreakContext tieBreaks)
        {
            // Rung 1 is always Score DESC — that is what "rank" means, and it is
            // core-owned rather than class data. A phase stating NO tie-breaks
            // keeps the display rung 2 (the PreDropScore countback); a phase
            // stating a list SUPERSEDES rung 2, and the FIRST non-comparator
            // rung halts evaluation — rungs after it stay dormant.
            var directives = tieBreaks.Directives;
            var halt = directives.FirstOrDefault(
                d => d is not BestDroppedScore and not QualifyingPosition);
            var keyRungs = directives
                .TakeWhile(d => d is BestDroppedScore or QualifyingPosition)
                .ToArray();

            var haltIndex = halt is null ? -1 : directives.IndexOf(halt);
            var dormantRungs = haltIndex < 0
                ? Array.Empty<TieBreakDirective>()
                : [.. directives.Skip(haltIndex + 1).Where(d => d is BestDroppedScore or QualifyingPosition)];

            return new RankLadder
            {
                TieBreaks = tieBreaks,
                Directives = directives,
                KeyRungs = keyRungs,
                Halt = halt,
                DormantRungs = dormantRungs,
            };
        }

        public int Compare(FinalCompetitorScore a, FinalCompetitorScore b)
        {
            // Rung 1, higher is better.
            var c = b.Score.CompareTo(a.Score);
            if (c != 0)
            {
                return c;
            }

            foreach (var rung in KeyRungs)
            {
                switch (rung)
                {
                    case BestDroppedScore:
                        // Higher is better ("the best dropped score defines
                        // the ranking").
                        c = b.BestDroppedScore.CompareTo(a.BestDroppedScore);
                        if (c != 0)
                        {
                            return c;
                        }
                        break;
                    case QualifyingPosition:
                        // A better prior placing is the LOWER number —
                        // ascending ("their respective position in the
                        // qualifying rounds"). A competitor with no figure
                        // cannot be separated on this rung: the pair stays
                        // tied (unreachable in the single-phase world — D9).
                        var hasA = TieBreaks.QualifyingPositions.TryGetValue(a.CompetitorRef, out var posA);
                        var hasB = TieBreaks.QualifyingPositions.TryGetValue(b.CompetitorRef, out var posB);
                        if (hasA && hasB)
                        {
                            c = posA.CompareTo(posB);
                            if (c != 0)
                            {
                                return c;
                            }
                        }
                        break;
                }
            }

            // The display ladder's rung 2 — the PreDropScore countback —
            // belongs to the ABSENT policy only: a stated list supersedes it, so
            // an empty policy is exactly the pre-policy two-rung ladder and any
            // stated list ends here.
            if (Directives.IsEmpty)
            {
                c = b.PreDropScore.CompareTo(a.PreDropScore);
                if (c != 0)
                {
                    return c;
                }
            }

            return 0;
        }

        public int CompareDormant(FinalCompetitorScore a, FinalCompetitorScore b)
        {
            foreach (var rung in DormantRungs)
            {
                switch (rung)
                {
                    case BestDroppedScore:
                        // Higher is better — same logic as the pre-halt rung.
                        var c = b.BestDroppedScore.CompareTo(a.BestDroppedScore);
                        if (c != 0)
                        {
                            return c;
                        }
                        break;
                    case QualifyingPosition:
                        // A better prior placing is the LOWER number —
                        // ascending; absent entries stay tied — same logic as
                        // the pre-halt rung.
                        var hasA = TieBreaks.QualifyingPositions.TryGetValue(a.CompetitorRef, out var posA);
                        var hasB = TieBreaks.QualifyingPositions.TryGetValue(b.CompetitorRef, out var posB);
                        if (hasA && hasB)
                        {
                            c = posA.CompareTo(posB);
                            if (c != 0)
                            {
                                return c;
                            }
                        }
                        break;
                }
            }

            return 0;
        }
    }

    /// <summary>
    /// The D4 lookup: the last outcome in log order whose directive kind
    /// matches <paramref name="halt"/> and whose key set equals the tie
    /// group's ref set (order-independent, exact — all members, each once),
    /// or null when no outcome matches. A reshaped group (score amendment,
    /// later DQ, amended ladder) stops matching and surfaces as pending again.
    /// </summary>
    private static ResolvedTieBreakOutcome? FindMatchingOutcome(
        ImmutableArray<ResolvedTieBreakOutcome> outcomes,
        TieBreakDirective halt,
        List<FinalCompetitorScore> ranked,
        int from,
        int to)
    {
        if (outcomes.IsDefaultOrEmpty)
            return null;

        for (var m = outcomes.Length - 1; m >= 0; m--)
        {
            var candidate = outcomes[m];
            if (candidate.Directive.GetType() != halt.GetType())
                continue;
            if (candidate.PlacesByCompetitor.Count != to - from)
                continue;

            var covers = true;
            for (var k = from; k < to; k++)
            {
                if (!candidate.PlacesByCompetitor.ContainsKey(ranked[k].CompetitorRef))
                {
                    covers = false;
                    break;
                }
            }

            if (covers)
                return candidate;
        }

        return null;
    }
}

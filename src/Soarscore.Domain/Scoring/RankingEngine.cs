// Final placings from per-competitor scores, applying finalRanking and the tie-break ladder.
// Disqualified competitors get no placing.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>One recorded resolution of a halted tie group: the directive and the places awarded.</summary>
public sealed record ResolvedTieBreakOutcome(
    TieBreakDirective Directive,
    ImmutableDictionary<string, int> PlacesByCompetitor);

/// <summary>
/// One phase's ordered tie-break directives and the figures its comparator rungs read. An absent
/// qualifying position leaves the pair tied; the last matching recorded outcome wins.
/// </summary>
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
    /// Rank competitors by final scores, which the orchestrator has already combined across phases
    /// per <paramref name="finalRanking"/>.
    /// </summary>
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
    /// One phase's ladder: comparator rungs, the halt, then dormant rungs. Generic over the class.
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
            // Score descending is always rung 1. A stated tie-break list supersedes the countback rung, and its
            // first non-comparator rung halts evaluation.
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
                        // The lower prior placing is better; a competitor without one stays tied on this rung.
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

            // The PreDropScore countback applies only when no tie-break list is stated.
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
                        // The lower prior placing is better; absent entries stay tied.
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
    /// The last outcome in log order matching the halt's kind and exactly the tied refs, else null;
    /// so a reshaped group surfaces as pending again.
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

        return outcomes.Reverse().FirstOrDefault(candidate =>
            candidate.Directive.GetType() == halt.GetType()
            && candidate.PlacesByCompetitor.Count == to - from
            && ranked.GetRange(from, to - from).TrueForAll(r => candidate.PlacesByCompetitor.ContainsKey(r.CompetitorRef)));
    }
}

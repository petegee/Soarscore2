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
public static class RankingEngine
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

        // 2. The ladder. Rung 1 is always Score DESC — that is what "rank"
        // means, and it is core-owned rather than class data. A phase stating
        // NO tie-breaks (TieBreaks empty, the default) keeps the display rung
        // 2, the PreDropScore countback. A phase stating a list SUPERSEDES
        // rung 2: comparator rungs narrow tie groups in order, and the FIRST
        // non-comparator rung (operational, EqualPlaces or
        // UndefinedRequiresRuling) halts evaluation — rungs after it stay
        // dormant (F3F.1.13's bestDroppedScore fallback is stated for exactly
        // that future), so only the comparators before the halt are sort keys
        // (story D3). The engine evaluates rungs generically; it never
        // branches on which class is being run.
        var directives = tieBreaks.Directives;
        var halt = directives.FirstOrDefault(
            d => d is not BestDroppedScore and not QualifyingPosition);
        var keyRungs = directives
            .TakeWhile(d => d is BestDroppedScore or QualifyingPosition)
            .ToArray();

        // The dormant comparator rungs (D2): the BestDroppedScore /
        // QualifyingPosition directives stated AFTER the halt. Never
        // evaluated without a recorded outcome (trap 5); with one, they
        // separate only members sharing a recorded place, with the same
        // comparison logic as the pre-halt rungs.
        var haltIndex = halt is null ? -1 : directives.IndexOf(halt);
        var dormantRungs = haltIndex < 0
            ? Array.Empty<TieBreakDirective>()
            : [.. directives.Skip(haltIndex + 1).Where(d => d is BestDroppedScore or QualifyingPosition)];

        int CompareDormant(FinalCompetitorScore a, FinalCompetitorScore b)
        {
            foreach (var rung in dormantRungs)
            {
                switch (rung)
                {
                    case BestDroppedScore:
                        // Higher is better ("the best dropped score defines
                        // the ranking") — same logic as the pre-halt rung.
                        var c = b.BestDroppedScore.CompareTo(a.BestDroppedScore);
                        if (c != 0)
                            return c;
                        break;
                    case QualifyingPosition:
                        // A better prior placing is the LOWER number —
                        // ascending; absent entries stay tied — same logic
                        // as the pre-halt rung.
                        var hasA = tieBreaks.QualifyingPositions.TryGetValue(a.CompetitorRef, out var posA);
                        var hasB = tieBreaks.QualifyingPositions.TryGetValue(b.CompetitorRef, out var posB);
                        if (hasA && hasB)
                        {
                            c = posA.CompareTo(posB);
                            if (c != 0)
                                return c;
                        }
                        break;
                }
            }

            return 0;
        }

        int Compare(FinalCompetitorScore a, FinalCompetitorScore b)
        {
            // Rung 1, higher is better.
            var c = b.Score.CompareTo(a.Score);
            if (c != 0)
                return c;

            foreach (var rung in keyRungs)
            {
                switch (rung)
                {
                    case BestDroppedScore:
                        // Higher is better ("the best dropped score defines
                        // the ranking").
                        c = b.BestDroppedScore.CompareTo(a.BestDroppedScore);
                        if (c != 0)
                            return c;
                        break;
                    case QualifyingPosition:
                        // A better prior placing is the LOWER number —
                        // ascending ("their respective position in the
                        // qualifying rounds"). A competitor with no figure
                        // cannot be separated on this rung: the pair stays
                        // tied (unreachable in the single-phase world — D9).
                        var hasA = tieBreaks.QualifyingPositions.TryGetValue(a.CompetitorRef, out var posA);
                        var hasB = tieBreaks.QualifyingPositions.TryGetValue(b.CompetitorRef, out var posB);
                        if (hasA && hasB)
                        {
                            c = posA.CompareTo(posB);
                            if (c != 0)
                                return c;
                        }
                        break;
                }
            }

            // The display ladder's rung 2 — the PreDropScore countback —
            // belongs to the ABSENT policy only: a stated list supersedes it
            // (D3), so an empty policy is exactly the pre-policy two-rung
            // ladder (Invariant T, clause 2) and any stated list ends here —
            // including one whose first rung is operational, where countback
            // is precisely what the class refuses (F3B.2.8's answer to a tie
            // is fly, not count back).
            if (directives.IsEmpty)
            {
                c = b.PreDropScore.CompareTo(a.PreDropScore);
                if (c != 0)
                    return c;
            }

            return 0;
        }

        var ranked = active
            .Order(Comparer<FinalCompetitorScore>.Create(Compare))
            .ToList();

        // 3. Assign placings with ties — the same skip-ahead loop as always.
        var placings = new Dictionary<string, int>();
        var pending = ImmutableArray.CreateBuilder<PendingTieBreak>();
        var currentPlace = 1;
        var i = 0;

        while (i < ranked.Count)
        {
            // Find the end of the tie group: equal on every evaluated rung.
            var j = i + 1;
            while (j < ranked.Count && Compare(ranked[i], ranked[j]) == 0)
                j++;

            // All competitors from i to j-1 share place `currentPlace`.
            for (var k = i; k < j; k++)
            {
                placings[ranked[k].CompetitorRef] = currentPlace;
            }

            // Halt (story D5): a group the comparators could not separate
            // whose next unevaluated rung is operational or
            // UndefinedRequiresRuling keeps its shared places exactly as
            // assigned above and surfaces the requirement as data — a
            // read-side annotation, never a write gate (NFR-4). An EMPTY
            // policy never halts (its display ladder is the established
            // practice; PendingTieBreaks stays empty — Invariant T, clause 2).
            // An exhausted comparator ladder lands here with `halt` null:
            // shared places, settled, NO pending entry (F3J's fly-off: equal
            // aggregate and equal qualifying place share the final place — the
            // rulebook states nothing further). An EqualPlaces halt is ALSO
            // settled — the stated settlement (Pete's 2026-09-04 NZ ruling)
            // IS the shared place above, so nothing is pending; rungs after
            // it stay dormant.
            if (j - i > 1 && halt is not null and not EqualPlaces)
            {
                // Resolution (operational-tie-break-resolution story D4):
                // the LAST outcome whose directive kind matches the halt
                // (runtime-type equality, the decide's directiveNotStated
                // matcher) and whose key set equals the group's ref set
                // (order-independent, exact) resolves the group. A
                // non-matching outcome is inert — today's behaviour verbatim.
                var match = FindMatchingOutcome(tieBreaks.Outcomes, halt, ranked, i, j);

                if (match is null)
                {
                    pending.Add(new PendingTieBreak(
                        [.. ranked.Skip(i).Take(j - i).Select(s => s.CompetitorRef)],
                        halt));
                }
                else
                {
                    // Order the slice by recorded place ASC, residual
                    // recorded ties by each dormant comparator rung; assign
                    // places within the slice with the usual skip-ahead from
                    // the group's place. NO PendingTieBreak entry. The
                    // group's place span, the skip-ahead arithmetic, and
                    // every competitor outside the group are untouched.
                    var slice = ranked.GetRange(i, j - i);
                    slice.Sort((a, b) =>
                    {
                        var c = match.PlacesByCompetitor[a.CompetitorRef]
                            .CompareTo(match.PlacesByCompetitor[b.CompetitorRef]);
                        return c != 0 ? c : CompareDormant(a, b);
                    });

                    var place = currentPlace;
                    var m = 0;
                    while (m < slice.Count)
                    {
                        var n = m + 1;
                        while (n < slice.Count
                            && match.PlacesByCompetitor[slice[m].CompetitorRef]
                                == match.PlacesByCompetitor[slice[n].CompetitorRef]
                            && CompareDormant(slice[m], slice[n]) == 0)
                        {
                            n++;
                        }

                        for (var k = m; k < n; k++)
                            placings[slice[k].CompetitorRef] = place;

                        place += n - m;
                        m = n;
                    }
                }
            }

            // Next place skips the tie group size.
            currentPlace += j - i;
            i = j;
        }

        // Disqualified competitors get no placing (excluded from dictionary).

        return new CompetitionResult(
            Scores: scores.ToImmutableDictionary(s => s.CompetitorRef),
            Placings: placings.ToImmutableDictionary()
        )
        {
            PendingTieBreaks = pending.ToImmutable(),
        };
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

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static partial class RankingEngine
{
    // Walk the ordered field, giving each tie group its shared place and
    // surfacing a halted group that no recorded outcome resolved as pending.
    private static (Dictionary<string, int> Placings, ImmutableArray<PendingTieBreak> Pending) AssignPlacings(
        List<FinalCompetitorScore> ranked, RankLadder ladder)
    {
        var placings = new Dictionary<string, int>();
        var pending = ImmutableArray.CreateBuilder<PendingTieBreak>();
        var currentPlace = 1;
        var i = 0;

        while (i < ranked.Count)
        {
            // Find the end of the tie group: equal on every evaluated rung.
            var j = i + 1;
            while (j < ranked.Count && ladder.Compare(ranked[i], ranked[j]) == 0)
            {
                j++;
            }

            // All competitors from i to j-1 share place `currentPlace`.
            foreach (var member in ranked.GetRange(i, j - i))
            {
                placings[member.CompetitorRef] = currentPlace;
            }

            // Halt: a group the comparators could not separate whose next
            // unevaluated rung is operational or UndefinedRequiresRuling keeps
            // its shared places exactly as assigned above and surfaces the
            // requirement as data — a read-side annotation, never a write gate
            // (NFR-4). An EMPTY policy never halts (PendingTieBreaks stays empty),
            // and an exhausted comparator ladder or an EqualPlaces halt is
            // settled — shared places, no pending entry.
            if (j - i > 1 && ladder.Halt is not null and not EqualPlaces)
            {
                // The LAST outcome whose directive kind matches the halt and
                // whose key set equals the group's ref set resolves the group;
                // a non-matching outcome is inert.
                var match = FindMatchingOutcome(ladder.TieBreaks.Outcomes, ladder.Halt, ranked, i, j);

                if (match is null)
                {
                    pending.Add(new PendingTieBreak(
                        [.. ranked.Skip(i).Take(j - i).Select(s => s.CompetitorRef)],
                        ladder.Halt));
                }
                else
                {
                    AssignResolvedGroupPlaces(ranked, ladder, match, i, j, currentPlace, placings);
                }
            }

            // Next place skips the tie group size.
            currentPlace += j - i;
            i = j;
        }

        return (placings, pending.ToImmutable());
    }

    // Order one resolved tie group by recorded place ASC (residual recorded ties
    // by each dormant comparator rung) and assign places within the slice with
    // the usual skip-ahead. The group's place span and every competitor outside
    // it are untouched.
    private static void AssignResolvedGroupPlaces(
        List<FinalCompetitorScore> ranked,
        RankLadder ladder,
        ResolvedTieBreakOutcome match,
        int from,
        int to,
        int groupPlace,
        Dictionary<string, int> placings)
    {
        var slice = ranked.GetRange(from, to - from);
        slice.Sort((a, b) =>
        {
            var c = match.PlacesByCompetitor[a.CompetitorRef]
                .CompareTo(match.PlacesByCompetitor[b.CompetitorRef]);
            return c != 0 ? c : ladder.CompareDormant(a, b);
        });

        var place = groupPlace;
        var m = 0;
        while (m < slice.Count)
        {
            var n = m + 1;
            while (n < slice.Count
                && match.PlacesByCompetitor[slice[m].CompetitorRef]
                    == match.PlacesByCompetitor[slice[n].CompetitorRef]
                && ladder.CompareDormant(slice[m], slice[n]) == 0)
            {
                n++;
            }

            foreach (var member in slice.GetRange(m, n - m))
            {
                placings[member.CompetitorRef] = place;
            }

            place += n - m;
            m = n;
        }
    }
}

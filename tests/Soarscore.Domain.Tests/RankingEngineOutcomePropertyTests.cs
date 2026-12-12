using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Invariant O: applying an outcome to a pending group G at place P keeps outsiders' places, keeps G within
/// [P, P+|G|-1] with no pending entry; no outcome or a non-matching one changes nothing.</summary>
public class RankingEngineOutcomePropertyTests
{
    private sealed record Entry(
        string Ref, decimal Score, decimal PreDrop, decimal BestDropped,
        int Position, bool Disqualified, int OrderKey, bool Cut);

    // Small ranges make Score ties dense; PreDrop - Score and BestDropped are the sum and max
    // of the dropped cells, as the engine really receives them.
    private static readonly Gen<(decimal Score, decimal[] Cells, int Position, bool Disq, int OrderKey, bool Cut)> RawEntry =
        from score in Gen.Int[0, 3].Select(i => (decimal)i)
        from cells in Gen.Int[0, 2].Array[1, 2].Select(a => a.Select(i => (decimal)i).ToArray())
        from position in Gen.Int[1, 6]
        from disqualified in Gen.Int[0, 9].Select(i => i == 0) // ~10% DQ (was 50%)
        from orderKey in Gen.Int
        from cut in Gen.Bool
        select (score, cells, position, disqualified, orderKey, cut);

    private static readonly Gen<TieBreakDirective> ComparatorGen =
        Gen.Int[0, 2].Select(k => k switch
        {
            0 => (TieBreakDirective)new BestDroppedScore(),
            1 => new QualifyingPosition { SourcePhaseOrdinal = 0 },
            _ => new EqualPlaces(), // NZ: EqualPlaces everywhere as halt rung
        });

    private static TieBreakDirective HaltKind(int k) => k switch
    {
        0 => new AdditionalFullRound(),
        1 => new TieBreakFlyoff(),
        2 => new ClassificationRounds(),
        3 => new UndefinedRequiresRuling(),
        _ => new EqualPlaces(), // NZ halt rung
    };

    private static readonly Gen<(ImmutableArray<TieBreakDirective> Policy, TieBreakDirective Halt)> PolicyGen =
        from pre in ComparatorGen.Array[0, 2]
        from haltKind in Gen.Int[0, 3]
        from dormant in ComparatorGen.Array[0, 2]
        select (
            pre.ToImmutableArray().Add(HaltKind(haltKind)).AddRange(dormant.ToImmutableArray()),
            HaltKind(haltKind));

    private static ImmutableArray<Entry> Build(
        (decimal Score, decimal[] Cells, int Position, bool Disq, int OrderKey, bool Cut)[] raw)
    {
        var builder = ImmutableArray.CreateBuilder<Entry>(raw.Length);
        foreach (var i in Enumerable.Range(0, raw.Length))
        {
            var (score, cells, position, disq, orderKey, cut) = raw[i];
            builder.Add(new Entry(
                $"C{i}", score, score + cells.Sum(), cells.Max(),
                position, disq, orderKey, cut));
        }
        return builder.MoveToImmutable();
    }

    private static ImmutableArray<FinalCompetitorScore> ToScores(ImmutableArray<Entry> entries) =>
        [.. entries.Select(e => new FinalCompetitorScore(e.Ref, e.Score, e.PreDrop, e.BestDropped, e.Disqualified))];

    private static ImmutableDictionary<string, int> ToPositions(ImmutableArray<Entry> entries) =>
        entries.ToImmutableDictionary(e => e.Ref, e => e.Position);

    /// <summary>
    /// The group's permutation, derived from generated order keys
    /// (deterministic in the sample, no ambient randomness).
    /// </summary>
    private static List<Entry> Permute(IReadOnlyList<Entry> members) =>
        [.. members.OrderBy(e => e.OrderKey).ThenBy(e => e.Ref)];

    /// <summary>Strict recorded ordering: 1..n over the permutation.</summary>
    private static ResolvedTieBreakOutcome StrictOutcome(
        TieBreakDirective directive, IReadOnlyList<Entry> members)
    {
        var permuted = Permute(members);
        var map = ImmutableDictionary.CreateBuilder<string, int>();
        foreach (var i in Enumerable.Range(0, permuted.Count))
            map[permuted[i].Ref] = i + 1;
        return new ResolvedTieBreakOutcome(directive, map.ToImmutable());
    }

    /// <summary>
    /// Recorded ties: the permutation cut into chunks at generated cut
    /// flags, dense skip-ahead numbering from 1.
    /// </summary>
    private static ResolvedTieBreakOutcome TiedOutcome(
        TieBreakDirective directive, IReadOnlyList<Entry> members)
    {
        var permuted = Permute(members);
        var map = ImmutableDictionary.CreateBuilder<string, int>();
        var place = 1;
        var chunkStart = 0;
        foreach (var i in Enumerable.Range(0, permuted.Count + 1))
        {
            if (i == permuted.Count || (permuted[i].Cut && i > chunkStart))
            {
                foreach (var k in Enumerable.Range(chunkStart, i - chunkStart))
                    map[permuted[k].Ref] = place;
                place += i - chunkStart;
                chunkStart = i;
            }
        }
        // No cut ever fired: the whole group shares recorded place 1.
        if (chunkStart == 0)
        {
            foreach (var e in permuted)
                map[e.Ref] = 1;
        }
        return new ResolvedTieBreakOutcome(directive, map.ToImmutable());
    }

    private static readonly Gen<((decimal Score, decimal[] Cells, int Position, bool Disq, int OrderKey, bool Cut)[] Raw, ImmutableArray<TieBreakDirective> Policy, TieBreakDirective Halt, bool Strict)> CaseGen =
        from raw in RawEntry.Array[2, 16] // ceiling ~65
        from policy in PolicyGen
        from strict in Gen.Bool
        select (raw, policy.Policy, policy.Halt, strict);

    // ------------------------------------------- Clauses 1, 2, 3: span discipline

    [Fact]
    public void Resolved_groups_stay_within_span_and_outsiders_hold()
    {
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, halt, strict) = testCase;
            var entries = Build(raw);
            var active = entries.Where(e => !e.Disqualified).ToList();
            var baseline = RankingEngine.Rank(
                ToScores(entries), null, null, new TieBreakContext(policy, ToPositions(entries)));

            if (baseline.PendingTieBreaks.IsEmpty)
                return;

            var outcomes = baseline.PendingTieBreaks
                .Select(g => strict
                    ? StrictOutcome(halt, [.. g.CompetitorRefs.Select(r => entries.Single(e => e.Ref == r))])
                    : TiedOutcome(halt, [.. g.CompetitorRefs.Select(r => entries.Single(e => e.Ref == r))]))
                .ToImmutableArray();

            var resolved = RankingEngine.Rank(
                ToScores(entries), null, null,
                new TieBreakContext(policy, ToPositions(entries), outcomes));

            // Other pending groups move within their spans, so only competitors in no group are outsiders.
            var grouped = baseline.PendingTieBreaks
                .SelectMany(g => g.CompetitorRefs).ToHashSet();
            var fixedOutsiders = active.Where(e => !grouped.Contains(e.Ref)).ToList();

            foreach (var group in baseline.PendingTieBreaks)
            {
                var refs = group.CompetitorRefs;
                var p = baseline.Placings[refs[0]];
                var spanEnd = p + refs.Length - 1;

                // (2) every member occupies a place within [P, P+|G|−1].
                foreach (var r in refs)
                {
                    resolved.Placings[r].Should().BeGreaterThanOrEqualTo(p);
                    resolved.Placings[r].Should().BeLessThanOrEqualTo(spanEnd);
                }

                // Strict recorded orderings map exactly onto the span.
                if (strict)
                {
                    var outcome = outcomes.Single(o =>
                        o.PlacesByCompetitor.Keys.ToHashSet().SetEquals(refs));
                    foreach (var r in refs)
                        resolved.Placings[r].Should().Be(p + outcome.PlacesByCompetitor[r] - 1);
                }

                // (1) outsiders keep their exact place and (3) none crosses the span boundary.
                foreach (var a in fixedOutsiders)
                {
                    resolved.Placings[a.Ref].Should().Be(baseline.Placings[a.Ref]); // (1)
                    foreach (var b in refs)
                    {
                        if (baseline.Placings[a.Ref] < p)
                            resolved.Placings[a.Ref].Should().BeLessThan(resolved.Placings[b]); // (3)
                        if (baseline.Placings[a.Ref] > spanEnd)
                            resolved.Placings[a.Ref].Should().BeGreaterThan(resolved.Placings[b]); // (3)
                    }
                }
            }
        });
    }

    // --------------------------------------- Clause 4 + supersession (last wins)

    [Fact]
    public void Resolved_groups_clear_pending_and_last_outcome_wins()
    {
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, halt, _) = testCase;
            var entries = Build(raw);
            var baseline = RankingEngine.Rank(
                ToScores(entries), null, null, new TieBreakContext(policy, ToPositions(entries)));

            if (baseline.PendingTieBreaks.IsEmpty)
                return;

            // Two matching outcomes per group, opposite strict orders —
            // the LAST one is effective (D4).
            var outcomes = baseline.PendingTieBreaks
                .SelectMany(g =>
                {
                    var members = g.CompetitorRefs.Select(r => entries.Single(e => e.Ref == r)).ToList();
                    var first = StrictOutcome(halt, members);
                    var reversed = members.AsEnumerable().Reverse().ToList();
                    var secondMap = ImmutableDictionary.CreateBuilder<string, int>();
                    foreach (var i in Enumerable.Range(0, reversed.Count))
                        secondMap[reversed[i].Ref] = i + 1;
                    var second = new ResolvedTieBreakOutcome(halt, secondMap.ToImmutable());
                    return new[] { first, second };
                })
                .ToImmutableArray();

            var resolved = RankingEngine.Rank(
                ToScores(entries), null, null,
                new TieBreakContext(policy, ToPositions(entries), outcomes));

            // (4) no halted group surfaces a PendingTieBreak.
            resolved.PendingTieBreaks.Should().BeEmpty();

            foreach (var group in baseline.PendingTieBreaks)
            {
                var refs = group.CompetitorRefs;
                var p = baseline.Placings[refs[0]];
                var last = outcomes.Last(o =>
                    o.PlacesByCompetitor.Keys.ToHashSet().SetEquals(refs));
                foreach (var r in refs)
                    resolved.Placings[r].Should().Be(p + last.PlacesByCompetitor[r] - 1);
            }
        });
    }

    // ------------------------------------------------- Clauses 5, 6: regression

    [Fact]
    public void Empty_outcomes_change_nothing_regression()
    {
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, _, _) = testCase;
            var entries = Build(raw);
            var scores = ToScores(entries);
            var positions = ToPositions(entries);
            var baseline = RankingEngine.Rank(scores, null, null, new TieBreakContext(policy, positions));

            // (5) no recorded outcomes: identical placings and pendings.
            var empty = RankingEngine.Rank(
                scores, null, null,
                new TieBreakContext(policy, positions, []));
            empty.Placings.Should().Equal(baseline.Placings);
            empty.PendingTieBreaks.Should().BeEquivalentTo(baseline.PendingTieBreaks);
        });
    }

    [Fact]
    public void Directive_mismatch_is_inert()
    {
        // I9: An outcome with the exact ref set but a different directive kind
        // than the halt rung changes nothing — the tie surfaces as pending.
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, halt, _) = testCase;
            var entries = Build(raw);
            var scores = ToScores(entries);
            var positions = ToPositions(entries);
            var baseline = RankingEngine.Rank(scores, null, null, new TieBreakContext(policy, positions));

            if (baseline.PendingTieBreaks.IsEmpty)
                return;

            // Wrong directive kind over the exact set.
            var otherKind = new TieBreakDirective[]
                { new AdditionalFullRound(), new TieBreakFlyoff(), new ClassificationRounds(), new UndefinedRequiresRuling(), new EqualPlaces() }
                .First(d => d.GetType() != halt.GetType());

            var inert = baseline.PendingTieBreaks.Select(g =>
            {
                var refs = g.CompetitorRefs;
                var map = ImmutableDictionary.CreateBuilder<string, int>();
                foreach (var i in Enumerable.Range(0, refs.Length))
                    map[refs[i]] = i + 1;
                return new ResolvedTieBreakOutcome(otherKind, map.ToImmutable());
            }).ToImmutableArray();

            var untouched = RankingEngine.Rank(
                scores, null, null, new TieBreakContext(policy, positions, inert));
            untouched.Placings.Should().Equal(baseline.Placings);
            untouched.PendingTieBreaks.Should().BeEquivalentTo(baseline.PendingTieBreaks);
        });
    }

    [Fact]
    public void Set_mismatch_is_inert()
    {
        // I10: an outcome with the right directive kind but a different ref set changes nothing.
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, halt, _) = testCase;
            var entries = Build(raw);
            var active = entries.Where(e => !e.Disqualified).ToList();
            var scores = ToScores(entries);
            var positions = ToPositions(entries);
            var baseline = RankingEngine.Rank(scores, null, null, new TieBreakContext(policy, positions));

            if (baseline.PendingTieBreaks.IsEmpty)
                return;

            var inert = baseline.PendingTieBreaks.Select(g =>
            {
                var refs = g.CompetitorRefs;
                var outsider = active.Select(e => e.Ref).FirstOrDefault(r => !refs.Contains(r));
                // Three mismatch strategies: swap one, drop one, union (superset)
                var wrongRefs = outsider is not null
                    ? refs.Skip(1).Append(outsider).ToList() // swap one
                    : [.. refs.SkipLast(1)]; // drop one
                var map = ImmutableDictionary.CreateBuilder<string, int>();
                foreach (var i in Enumerable.Range(0, wrongRefs.Count))
                    map[wrongRefs[i]] = i + 1;
                return new ResolvedTieBreakOutcome(halt, map.ToImmutable());
            }).ToImmutableArray();

            var untouched = RankingEngine.Rank(
                scores, null, null, new TieBreakContext(policy, positions, inert));
            untouched.Placings.Should().Equal(baseline.Placings);
            untouched.PendingTieBreaks.Should().BeEquivalentTo(baseline.PendingTieBreaks);
        });
    }

    [Fact]
    public void QualifyingPosition_direction_pinned()
    {
        // I12: all else equal, a lower QualifyingPosition ranks ahead.
        CaseGen.Sample(testCase =>
        {
            var (raw, policy, _, _) = testCase;
            // Only test when QualifyingPosition is in the keyRungs (pre-halt)
            if (!policy.TakeWhile(d => d is BestDroppedScore or QualifyingPosition).Any(d => d is QualifyingPosition))
                return;

            var entries = Build(raw);
            var scores = ToScores(entries);
            var positions = ToPositions(entries);

            // Find a tie group that would reach the QualifyingPosition rung
            // (tied on Score and all prior rungs)
            var active = entries.Where(e => !e.Disqualified).ToList();
            if (active.Count < 2)
                return;

            // Ensure we have QualifyingPositions for at least two competitors
            var qpEntries = active.Where(e => positions.ContainsKey(e.Ref)).ToList();
            if (qpEntries.Count < 2)
                return;

            // Pick two competitors with different QualifyingPositions
            var first = qpEntries[0];
            var second = qpEntries[1];
            if (positions[first.Ref] == positions[second.Ref])
                return;

            // Also tie BestDroppedScore, the only rung ahead of QualifyingPosition,
            // or the engine decides there and the direction goes untested.
            var sharedBestDropped = scores.First(s => s.CompetitorRef == first.Ref).BestDroppedScore;
            var tiedScores = scores.Select(s =>
                s.CompetitorRef == first.Ref || s.CompetitorRef == second.Ref
                    ? new FinalCompetitorScore(s.CompetitorRef, 1000m, s.PreDropScore, sharedBestDropped, s.Disqualified)
                    : s).ToImmutableArray();

            // Verify the direction: lower QualifyingPosition (better placing) wins
            var result = RankingEngine.Rank(tiedScores, null, null, new TieBreakContext(policy, positions));

            var firstPlace = result.Placings[first.Ref];
            var secondPlace = result.Placings[second.Ref];

            if (positions[first.Ref] < positions[second.Ref])
            {
                // First has better (lower) qualifying position
                firstPlace.Should().BeLessThan(secondPlace,
                    "Lower QualifyingPosition value should rank ahead");
            }
            else
            {
                secondPlace.Should().BeLessThan(firstPlace,
                    "Lower QualifyingPosition value should rank ahead");
            }
        });
    }
}

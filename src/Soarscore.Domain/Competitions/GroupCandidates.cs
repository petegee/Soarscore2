namespace Soarscore.Domain.Competitions;

/// <summary>Counts the search steps one attempt may spend; the same inputs always stop at the same step.</summary>
internal sealed class StepBudget(long limit)
{
    public bool Exhausted => Used > limit;

    public long Used { get; private set; }

    public void Spend(int steps) => Used += steps;
}

/// <summary>
/// Lazily yields the groups of one size, best first: by the worst resultant pairing, then the sum
/// of resultant pairings, then field order. A resultant pairing is a pair's earlier shared
/// groups plus one. Each worst pairing is searched by raising a sum limit one step at a time, so
/// the best candidates arrive without building and sorting every subset. When the step budget
/// runs out, a stream allowed to fill greedily ends with one group built pilot by pilot instead.
/// </summary>
internal sealed class GroupCandidates(PairTable table, StepBudget steps, int size, int pilotCount)
{
    private readonly int[] chosen = new int[size];
    private readonly int[][] pools = [.. Enumerable.Range(0, size + 1).Select(_ => new int[pilotCount])];
    private readonly int[] poolLength = new int[size + 1];
    private readonly int[] positions = new int[size + 1];
    private readonly int[] sums = new int[size + 1];
    private readonly int[] violations = new int[size + 1];
    private readonly bool[] worstReached = new bool[size + 1];
    private int nextLimit;

    /// <summary>
    /// Candidates among <paramref name="pool"/> (ascending pilots) whose pairs all resolve to
    /// <paramref name="ceiling"/> or below and hold at most <paramref name="violationBudget"/>
    /// protected pairs. The yielded array is reused by the next candidate.
    /// </summary>
    public IEnumerable<(int[] Members, int Violations)> Candidates(
        int[] pool, int ceiling, int violationBudget, bool[]? forbidden, bool fillGreedilyWhenExhausted)
    {
        var open = forbidden is null ? pool : [.. pool.Where(pilot => !forbidden[pilot])];
        if (size < 2)
        {
            foreach (var members in SmallGroups(open))
            {
                yield return (members, 0);
            }

            yield break;
        }

        var pairTotal = size * (size - 1) / 2;
        foreach (var worst in Enumerable.Range(1, ceiling))
        {
            var limit = pairTotal + worst - 1;
            while (limit != int.MaxValue && !steps.Exhausted)
            {
                foreach (var candidate in Pass(open, worst, limit, violationBudget))
                {
                    yield return candidate;
                }

                limit = this.nextLimit;
            }

            if (steps.Exhausted)
            {
                break;
            }
        }

        if (fillGreedilyWhenExhausted && steps.Exhausted && GreedyGroup(open, violationBudget) is { } fill)
        {
            yield return fill;
        }
    }

    /// <summary>Builds a group pilot by pilot, each time adding whoever has the fewest protected pairs, then the lowest worst and sum of resultant pairings, then field order.</summary>
    private (int[] Members, int Violations)? GreedyGroup(int[] open, int violationBudget)
    {
        if (open.Length < size)
        {
            return null;
        }

        var picked = new List<int>(size);
        var remaining = open.ToList();
        while (picked.Count < size)
        {
            var next = remaining.MinBy(pilot => AddedCost(picked, pilot));
            picked.Add(next);
            remaining.Remove(next);
        }

        picked.Sort();
        var protectedPairs = picked.PairsOf().Count(pair => table.IsProtected(pair.First, pair.Second));
        return protectedPairs <= violationBudget ? ([.. picked], protectedPairs) : null;
    }

    private (int Protected, int Worst, int Sum) AddedCost(List<int> picked, int pilot)
    {
        var resultants = picked.Select(member => table.Count(member, pilot) + 1).ToList();
        return (
            picked.Count(member => table.IsProtected(member, pilot)),
            resultants.DefaultIfEmpty(0).Max(),
            resultants.Sum());
    }

    private IEnumerable<int[]> SmallGroups(int[] open) =>
        size == 0 ? [[]] : open.Select(pilot => new[] { pilot });

    /// <summary>
    /// Depth-first in field order over groups whose worst pairing is exactly
    /// <paramref name="worst"/> and whose sum is exactly <paramref name="limit"/>. Branches over the
    /// limit record the lowest sum they could still reach in <see cref="nextLimit"/>.
    /// </summary>
    private IEnumerable<(int[] Members, int Violations)> Pass(int[] open, int worst, int limit, int violationBudget)
    {
        var pairTotal = size * (size - 1) / 2;
        var needsWorstPair = worst > 1;
        this.nextLimit = int.MaxValue;
        open.CopyTo(this.pools[0], 0);
        this.poolLength[0] = open.Length;
        this.positions[0] = 0;
        this.sums[0] = 0;
        this.violations[0] = 0;
        this.worstReached[0] = false;

        var depth = 0;
        while (depth >= 0 && !steps.Exhausted)
        {
            if (this.poolLength[depth] - this.positions[depth] < size - depth)
            {
                depth--;
                continue;
            }

            var pilot = this.pools[depth][this.positions[depth]++];
            steps.Spend(1);
            var (sum, hitsWorst, protectedPairs) = Extend(depth, pilot, worst);
            var lowestFinalSum = sum + pairTotal - (depth * (depth + 1) / 2)
                + (needsWorstPair && !hitsWorst ? worst - 1 : 0);
            if (lowestFinalSum > limit)
            {
                this.nextLimit = Math.Min(this.nextLimit, lowestFinalSum);
                continue;
            }

            if (this.violations[depth] + protectedPairs > violationBudget)
            {
                continue;
            }

            this.chosen[depth] = pilot;
            if (depth == size - 1)
            {
                if (sum == limit && (!needsWorstPair || hitsWorst))
                {
                    yield return (this.chosen, this.violations[depth] + protectedPairs);
                }

                continue;
            }

            if (Narrow(depth, pilot, worst, sum, hitsWorst, protectedPairs))
            {
                depth++;
            }
        }
    }

    private (int Sum, bool HitsWorst, int Protected) Extend(int depth, int pilot, int worst)
    {
        var sum = this.sums[depth];
        var hitsWorst = this.worstReached[depth];
        var protectedPairs = 0;
        foreach (var member in this.chosen.AsSpan(0, depth))
        {
            var resultant = table.Count(member, pilot) + 1;
            sum += resultant;
            hitsWorst |= resultant == worst;
            protectedPairs += table.IsProtected(member, pilot) ? 1 : 0;
        }

        return (sum, hitsWorst, protectedPairs);
    }

    /// <summary>Sets up the next depth with the later pilots that pair with <paramref name="pilot"/> within <paramref name="worst"/>; false when too few remain.</summary>
    private bool Narrow(int depth, int pilot, int worst, int sum, bool hitsWorst, int protectedPairs)
    {
        var from = this.positions[depth];
        var length = this.poolLength[depth];
        steps.Spend(length - from);

        var next = this.pools[depth + 1];
        var count = 0;
        foreach (var later in this.pools[depth].AsSpan(from, length - from))
        {
            if (table.Count(pilot, later) + 1 <= worst)
            {
                next[count++] = later;
            }
        }

        if (count < size - depth - 1)
        {
            return false;
        }

        this.poolLength[depth + 1] = count;
        this.positions[depth + 1] = 0;
        this.sums[depth + 1] = sum;
        this.violations[depth + 1] = this.violations[depth] + protectedPairs;
        this.worstReached[depth + 1] = hitsWorst;
        return true;
    }
}

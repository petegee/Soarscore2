using System.Collections.Immutable;

namespace Soarscore.Domain.Competitions;

/// <summary>
/// Finds one partition of the field into groups of the requested sizes, round after round, with
/// the fewest repeat pairings. Pilots are field positions; every partition keeps field order
/// within and between groups so the same inputs give the same draw.
/// </summary>
internal sealed class RoundSearch(int pilotCount, IEnumerable<(int A, int B)> protectedPairs)
{
    /// <summary>
    /// Search steps the first round of a phase may spend proving which repeat ceiling works. Past
    /// it the round stops proving and fills its groups greedily, so a draw is never held up by a
    /// proof that no repeat-free partition exists. A search that finishes sooner is unaffected.
    /// </summary>
    internal const long StepLimit = 10_000_000;

    /// <summary>The fewest steps a later round is allowed; each search that runs out halves the next search's allowance down to this.</summary>
    internal const long MinimumStepLimit = 250_000;

    private readonly PairTable table = new(pilotCount, protectedPairs);
    private long stepLimit = StepLimit;

    /// <summary>How many round searches reached the step limit; a round with a back-to-back retry can count twice.</summary>
    public int ExhaustedRounds { get; private set; }

    public void StartPhase()
    {
        this.table.Clear();
        this.stepLimit = StepLimit;
    }

    public void Record(IEnumerable<int[]> groups)
    {
        foreach (var group in groups)
        {
            this.table.Record(group);
        }
    }

    /// <summary>
    /// The partition for one round, or null when no ceiling admits one within
    /// <paramref name="violationBudget"/> protected pairs. The lowest repeat ceiling that works
    /// wins; the highest one tried constrains nothing, so only protection can defeat it.
    /// Pilots in <paramref name="avoidInFirstGroup"/> stay out of the first group.
    /// </summary>
    public int[][]? BuildRound(ImmutableArray<int> sizes, int violationBudget, int[]? avoidInFirstGroup)
    {
        var forbidden = avoidInFirstGroup is null ? null : Mask(avoidInFirstGroup);
        var steps = new StepBudget(this.stepLimit);
        var currentMax = this.table.MaxCount;
        var lowestCeiling = Math.Max(1, currentMax);

        var groups = Enumerable.Range(lowestCeiling, currentMax + 2 - lowestCeiling)
            .Select(ceiling => new Attempt(this.table, sizes, ceiling, ceiling == currentMax + 1, forbidden, pilotCount, steps)
                .Run(violationBudget))
            .FirstOrDefault(attempt => attempt is not null);
        if (steps.Exhausted)
        {
            ExhaustedRounds++;
            this.stepLimit = Math.Max(MinimumStepLimit, this.stepLimit / 2);
        }

        return groups;
    }

    private bool[] Mask(int[] pilots)
    {
        var mask = new bool[pilotCount];
        foreach (var pilot in pilots)
        {
            mask[pilot] = true;
        }

        return mask;
    }

    private sealed class Attempt
    {
        private readonly ImmutableArray<int> sizes;
        private readonly int ceiling;
        private readonly bool isLast;
        private readonly bool[]? forbiddenInFirstGroup;
        private readonly int pilotCount;
        private readonly StepBudget steps;
        private readonly GroupCandidates[] candidates;
        private readonly int[][] groups;
        private readonly HashSet<(int Group, int Budget, ulong[] Pilots)> deadEnds = new(new DeadEndComparer());

        public Attempt(
            PairTable table, ImmutableArray<int> sizes, int ceiling, bool isLast, bool[]? forbiddenInFirstGroup, int pilotCount, StepBudget steps)
        {
            this.sizes = sizes;
            this.ceiling = ceiling;
            this.isLast = isLast;
            this.forbiddenInFirstGroup = forbiddenInFirstGroup;
            this.pilotCount = pilotCount;
            this.steps = steps;
            this.candidates = [.. sizes.Select(size => new GroupCandidates(table, steps, size, pilotCount))];
            this.groups = new int[sizes.Length][];
        }

        /// <summary>
        /// The groups, or null when none fit under the ceiling or, short of the last ceiling, the
        /// step limit ended the proof.
        /// </summary>
        public int[][]? Run(int violationBudget) =>
            Solve(0, [.. Enumerable.Range(0, this.pilotCount)], violationBudget) ? this.groups : null;

        /// <summary>
        /// Places groups <paramref name="index"/> onward from <paramref name="unplaced"/>. A
        /// subproblem that fails is remembered: the same pilots left for the same groups with the
        /// same protection budget fail again however the earlier groups were arranged.
        /// </summary>
        private bool Solve(int index, int[] unplaced, int budget)
        {
            if (index == this.sizes.Length)
            {
                return true;
            }

            var key = (index, budget, Bits(unplaced));
            if (this.deadEnds.Contains(key))
            {
                return false;
            }

            var forbidden = index == 0 ? this.forbiddenInFirstGroup : null;
            foreach (var (members, violations) in this.candidates[index].Candidates(unplaced, this.ceiling, budget, forbidden, this.isLast))
            {
                if (Solve(index + 1, Without(unplaced, members), budget - violations))
                {
                    this.groups[index] = [.. members];
                    return true;
                }
            }

            if (!this.steps.Exhausted)
            {
                this.deadEnds.Add(key);
            }

            return false;
        }

        private ulong[] Bits(int[] pilots)
        {
            var words = new ulong[(this.pilotCount + 63) / 64];
            foreach (var pilot in pilots)
            {
                words[pilot / 64] |= 1UL << (pilot % 64);
            }

            return words;
        }

        private static int[] Without(int[] pilots, int[] members) =>
            [.. pilots.Where(pilot => !members.Contains(pilot))];
    }

    private sealed class DeadEndComparer : IEqualityComparer<(int Group, int Budget, ulong[] Pilots)>
    {
        public bool Equals((int Group, int Budget, ulong[] Pilots) x, (int Group, int Budget, ulong[] Pilots) y) =>
            x.Group == y.Group && x.Budget == y.Budget && x.Pilots.AsSpan().SequenceEqual(y.Pilots);

        public int GetHashCode((int Group, int Budget, ulong[] Pilots) obj)
        {
            var hash = new HashCode();
            hash.Add(obj.Group);
            hash.Add(obj.Budget);
            foreach (var word in obj.Pilots)
            {
                hash.Add(word);
            }

            return hash.ToHashCode();
        }
    }
}

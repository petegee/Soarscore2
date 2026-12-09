namespace Soarscore.Domain.Competitions;

/// <summary>How often each pair of pilots has shared a group so far, and which pairs are protected.</summary>
internal sealed class PairTable
{
    private readonly int pilotCount;
    private readonly int[] counts;
    private readonly bool[] protectedPairs;

    public PairTable(int pilotCount, IEnumerable<(int A, int B)> protectedPairs)
    {
        this.pilotCount = pilotCount;
        this.counts = new int[pilotCount * pilotCount];
        this.protectedPairs = new bool[pilotCount * pilotCount];
        foreach (var (a, b) in protectedPairs)
        {
            this.protectedPairs[(a * pilotCount) + b] = true;
            this.protectedPairs[(b * pilotCount) + a] = true;
        }
    }

    /// <summary>The highest number of times any pair has shared a group.</summary>
    public int MaxCount { get; private set; }

    public int Count(int a, int b) => this.counts[(a * this.pilotCount) + b];

    public bool IsProtected(int a, int b) => this.protectedPairs[(a * this.pilotCount) + b];

    public void Record(int[] group)
    {
        foreach (var (a, b) in group.PairsOf())
        {
            var count = this.counts[(a * this.pilotCount) + b] + 1;
            this.counts[(a * this.pilotCount) + b] = count;
            this.counts[(b * this.pilotCount) + a] = count;
            MaxCount = Math.Max(MaxCount, count);
        }
    }

    public void Clear()
    {
        Array.Clear(this.counts);
        MaxCount = 0;
    }
}

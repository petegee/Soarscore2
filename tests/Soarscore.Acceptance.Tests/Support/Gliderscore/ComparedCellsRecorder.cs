using System.Text.Json;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>
/// Writes each comparison's compared-cell counts (fixture, mode, grain) to a TestResults
/// file, to show a harness change compares as many cells.
/// </summary>
public static class ComparedCellsRecorder
{
    private static readonly Lock Gate = new();
    private static readonly SortedDictionary<string, SortedSet<int>> Counts = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static void Record(string slug, string mode, IReadOnlyDictionary<string, int> grains)
    {
        ArgumentNullException.ThrowIfNull(grains);

        lock (Gate)
        {
            foreach (var (grain, count) in grains)
            {
                var key = $"{slug} / {mode} / {grain}";
                if (!Counts.TryGetValue(key, out var seen))
                {
                    seen = [];
                    Counts[key] = seen;
                }

                seen.Add(count);
            }

            var directory = Path.Combine(
                Directory.GetParent(FixtureLoader.ResolveCorpusDirectory())!.Parent!.FullName,
                "TestResults");
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "gliderscore-compared-cells.json"),
                JsonSerializer.Serialize(Counts.ToDictionary(p => p.Key, p => p.Value.ToArray()), Indented));
        }
    }
}

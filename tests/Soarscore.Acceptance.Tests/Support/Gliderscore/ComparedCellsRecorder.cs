using System.Text.Json;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>
/// Writes the live compared-cell counts of every GliderScore comparison to
/// TestResults/gliderscore-compared-cells.json, keyed fixture / mode / grain,
/// so a change to the harness can be shown to compare exactly as many cells.
/// A key holds every distinct count seen, in ascending order.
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

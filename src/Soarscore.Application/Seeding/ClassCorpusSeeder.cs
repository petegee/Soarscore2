// Publishes the canonical class corpus through IDispatcher, the same door as user classes.
// Safe to re-run: publishing is idempotent by content hash. A bad file throws, failing startup.

using System.Text.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Seeding;

/// <summary>One corpus file that was sent through the publish command.</summary>
public sealed record ClassCorpusSeedEntry(string FileName, string ContentHash);

/// <summary>What one seeding pass sent. Empty means nothing was seeded.</summary>
public sealed record ClassCorpusSeedReport(IReadOnlyList<ClassCorpusSeedEntry> Published)
{
    public static readonly ClassCorpusSeedReport Empty = new([]);

    /// <summary>How many definitions were dispatched — 16 for the shipped corpus.</summary>
    public int Count => Published.Count;
}

public static class ClassCorpusSeeder
{
    /// <summary>Publishes every top-level <c>*.json</c> in <paramref name="directory"/> in file-name order;
    /// subdirectories hold tapes. Throws, naming the file, if one cannot be read or published.</summary>
    public static async Task<ClassCorpusSeedReport> SeedAsync(
        IDispatcher dispatcher, string directory, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"Class corpus directory '{directory}' does not exist — the host checks before calling SeedAsync, so this is a wiring error.");
        }

        var published = new List<ClassCorpusSeedEntry>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            var fileName = Path.GetFileName(file);
            var json = await File.ReadAllTextAsync(file, cancellationToken);

            ClassDefinition? definition;
            try
            {
                definition = JsonSerializer.Deserialize<ClassDefinition>(json, ClassDefinitionIngestion.Options);
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException(
                    $"Seed corpus file '{fileName}' is not valid ClassDefinition JSON: {exception.Message}", exception);
            }

            if (definition is null)
            {
                throw new InvalidOperationException($"Seed corpus file '{fileName}' deserialised to null.");
            }

            var result = await dispatcher.SendAsync(new PublishClassDefinition(definition), cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException(
                    $"Seed corpus file '{fileName}' failed to publish ({result.Code}): {result.Message}. Defects: " +
                    string.Join("; ", result.Defects.Select(d => $"{d.Code} at {d.Path}")));
            }

            published.Add(new ClassCorpusSeedEntry(fileName, result.Value));
        }

        return new ClassCorpusSeedReport(published);
    }
}

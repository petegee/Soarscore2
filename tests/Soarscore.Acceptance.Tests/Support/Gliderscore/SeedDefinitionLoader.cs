// Loads seed classes from the seed tool's JSON, the single source of truth, through the same
// ingestion options as a POST to /publish-class-definition.

using System.Text.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public static class SeedDefinitionLoader
{
    /// <summary>
    /// One seed class by its JSON file name (e.g. "80-nz-m-ales200.json").
    /// </summary>
    public static ClassDefinition Load(string fileName)
    {
        var path = Path.Combine(ResolveSeedDirectory(), fileName);

        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"Seed definition '{fileName}' has no file at {path}.");
        }

        return JsonSerializer.Deserialize<ClassDefinition>(File.ReadAllText(path), ClassDefinitionIngestion.Options)
            ?? throw new InvalidOperationException($"Seed definition '{path}' deserialised to null.");
    }

    /// <summary>Walks up from the base directory to the one holding tools/Soarscore.SeedData/json.</summary>
    public static string ResolveSeedDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        // The walk assigns DirectoryInfo.Parent, which is null at the root.
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "tools", "Soarscore.SeedData", "json");

            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent!;
        }

        throw new InvalidOperationException(
            $"No tools/Soarscore.SeedData/json directory found above {AppContext.BaseDirectory}.");
    }
}

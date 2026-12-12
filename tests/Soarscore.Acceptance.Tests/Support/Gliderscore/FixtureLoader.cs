// Loads fixtures from tests/GliderscoreFixtures, found by walking up from the test
// assembly; corpus-registry.json lists them.

using System.Text.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public static class FixtureLoader
{
    // Case-insensitive on purpose: GS exports mix PascalCase columns ("RoundNo")
    // with camelCase family fields ("durTargetTime") in one file.
    private static readonly JsonSerializerOptions FixtureJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Every slug the corpus runs: the registry's active entries, in registry order.</summary>
    public static IReadOnlyList<string> ActiveSlugs() =>
        [.. CorpusReplayRegistry.ManifestEntries().Where(e => e.Status == "active").Select(e => e.Slug)];

    /// <summary>
    /// Registry/folder completeness violations: an active entry with no folder, or a folder
    /// with scores-raw.json and no entry.
    /// </summary>
    public static IReadOnlyList<string> CompletenessViolations(
        string corpus, IReadOnlyList<CorpusManifestEntry> entries)
    {
        var violations = new List<string>();
        var registered = entries.Select(e => e.Slug).ToHashSet(StringComparer.Ordinal);

        violations.AddRange(entries
            .Where(e => e.Status == "active" && !Directory.Exists(Path.Combine(corpus, e.Slug)))
            .Select(e => $"active registry entry '{e.Slug}' has no fixture folder under {corpus}"));

        violations.AddRange(Directory.GetDirectories(corpus)
            .Select(Path.GetFileName)
            .Where(name => name is not null
                && !registered.Contains(name)
                && File.Exists(Path.Combine(corpus, name, "scores-raw.json")))
            .Order(StringComparer.Ordinal)
            .Select(name => $"fixture folder '{name}' holds fixture files but has no registry entry"));

        return violations;
    }

    public static GliderscoreFixture Load(string slug)
    {
        var directory = Path.Combine(ResolveCorpusDirectory(), slug);
        if (!Directory.Exists(directory))
        {
            throw new InvalidOperationException($"Fixture '{slug}' has no directory under {ResolveCorpusDirectory()}.");
        }

        var competition = Deserialize<CompetitionFile>(directory, "competition.json");
        var entries = Deserialize<EntriesFile>(directory, "entries.json");
        var scoresRaw = Deserialize<ScoresRawFile>(directory, "scores-raw.json");
        var expectedScores = Deserialize<ExpectedScoresFile>(directory, "expected-scores.json");
        var expectedResult = Deserialize<ExpectedResultFile>(directory, "expected-result.json");

        // Absent ⇒ empty ledger (D6): most fixtures have none to accept.
        var divergencesPath = Path.Combine(directory, "divergences.json");
        var divergences = File.Exists(divergencesPath)
            ? JsonSerializer.Deserialize<List<DivergenceEntry>>(
                File.ReadAllText(divergencesPath), FixtureJson)!.AsReadOnly()
            : [];

        // Absent means no oracle: only team overlap fixtures carry the ladder, and the
        // comparator, not the loader, guards its presence.
        var expectedTeamsPath = Path.Combine(directory, "expected-teams.json");
        var expectedTeams = File.Exists(expectedTeamsPath)
            ? JsonSerializer.Deserialize<ExpectedTeamsFile>(
                File.ReadAllText(expectedTeamsPath), FixtureJson)
            : null;

        // Uses the Api's ingestion options, so posting it to /publish-class-definition binds
        // as a human POST would.
        var definition = JsonSerializer.Deserialize<ClassDefinition>(
            File.ReadAllText(Path.Combine(directory, "class-definition.json")),
            ClassDefinitionIngestion.Options)
            ?? throw new InvalidOperationException($"Fixture '{slug}': class-definition.json deserialised to null.");

        return new GliderscoreFixture(
            Slug: slug,
            Directory: directory,
            Competition: competition,
            Entries: entries,
            ScoresRaw: scoresRaw,
            ExpectedScores: expectedScores,
            ExpectedResult: expectedResult,
            Divergences: divergences,
            Definition: definition,
            ExpectedTeams: expectedTeams);
    }

    /// <summary>The registry file, tests/GliderscoreFixtures/corpus-registry.json.</summary>
    public static string CorpusRegistryPath() =>
        Path.Combine(ResolveCorpusDirectory(), "corpus-registry.json");

    /// <summary>
    /// Walks up from AppContext.BaseDirectory to tests/GliderscoreFixtures, with no
    /// hardcoded depth.
    /// </summary>
    public static string ResolveCorpusDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        // `var` infers non-null but Parent is null at the root, so the check is real.
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "tests", "GliderscoreFixtures");

            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent!;
        }

        throw new InvalidOperationException(
            $"No tests/GliderscoreFixtures directory found above {AppContext.BaseDirectory}.");
    }

    private static T Deserialize<T>(string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);

        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), FixtureJson)
            ?? throw new InvalidOperationException($"{path} deserialised to null.");
    }
}

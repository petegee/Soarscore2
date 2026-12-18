using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>The project's shared context names every project folder and every subagent.</summary>
public sealed class RepositoryMapTests
{
    [Fact]
    public void The_map_names_every_project_folder_and_every_subagent()
    {
        var text = File.ReadAllText(Path.Combine(RepoScan.Root, "AGENTS.md"));
        var folders = RepoScan.Files("*.csproj", "src", "tools").Select(path => Path.GetDirectoryName(RepoScan.Relative(path))!.Replace('\\', '/')).ToList();
        var agents = Directory.EnumerateFiles(Path.Combine(RepoScan.Root, ".claude", "agents"), "*.md").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal).ToList();
        folders.Should().Contain("src/Soarscore.Domain");
        agents.Should().Contain("developer");

        RepoScan.Report(Missing(text, folders, agents!)).Should().BeEmpty();
    }

    [Fact]
    public void Catches_a_folder_and_a_subagent_the_map_lacks()
    {
        const string map = "## Repository map\n- `src/A` and tools/B/\n## Skills and subagents\n| `qa` |\n## Pointers\n`c` src/D";

        Missing(map, ["src/A", "tools/B", "src/C", "src/D"], ["qa", "c", "d"]).Should().Equal("src/C", "src/D", "c", "d");
    }

    [Fact]
    public void A_longer_name_does_not_satisfy_a_prefix_look_alike()
    {
        const string longer = "## Repository map\n- `src/Soarscore.Application` and xsrc/Soarscore.Domain\n## Skills and subagents\n| `qa` |";
        const string exact = "## Repository map\n- `src/Soarscore.App`, and `src/Soarscore.Domain` here\n## Skills and subagents\n| `qa` |";

        Missing(longer, ["src/Soarscore.App", "src/Soarscore.Domain"], ["qa"]).Should().Equal("src/Soarscore.App", "src/Soarscore.Domain");
        Missing(exact, ["src/Soarscore.App", "src/Soarscore.Domain"], ["qa"]).Should().BeEmpty();
    }

    private static IEnumerable<string> Missing(string text, IEnumerable<string> folders, IEnumerable<string> agents)
    {
        var map = Section(text, "## Repository map");
        var table = Section(text, "## Skills and subagents");

        return folders.Where(folder => !NamesWhole(map, folder))
            .Concat(agents.Where(agent => !NamesWhole(table, $"`{agent}`")));
    }

    private static bool NamesWhole(string text, string name) =>
        Regex.IsMatch(text, $@"(?<![^\s`]){Regex.Escape(name)}(?![^\s`/])");

    private static string Section(string text, string heading)
    {
        var start = text.IndexOf(heading, StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        var end = text.IndexOf("\n## ", start + heading.Length, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }
}

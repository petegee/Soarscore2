using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Claude Code and opencode agents of the same name share one body.</summary>
public sealed class AgentCopyTests
{
    [Fact]
    public void Every_Claude_agent_has_an_opencode_copy_with_the_same_body()
    {
        var agents = Directory.EnumerateFiles(Path.Combine(RepoScan.Root, ".claude", "agents"), "*.md").ToList();
        agents.Should().NotBeEmpty();

        RepoScan.Report(agents.SelectMany(path =>
        {
            var copy = Path.Combine(RepoScan.Root, ".opencode", "agents", Path.GetFileName(path));
            return Defects(RepoScan.Relative(path), File.ReadAllText(path), File.Exists(copy) ? File.ReadAllText(copy) : null);
        })).Should().BeEmpty();
    }

    [Theory]
    [InlineData("---\na: 1\n---\nBody", null)]
    [InlineData("---\na: 1\n---\nBody", "---\nb: 2\n---\nOther body")]
    public void Catches(string agent, string? copy) => Defects("x.md", agent, copy).Should().ContainSingle();

    [Fact]
    public void Ignores_differing_front_matter_and_line_endings() =>
        Defects("x.md", "---\na: 1\n---\nBody\n---\nmore", "---\r\nb: 2\r\n---\r\nBody\r\n---\r\nmore").Should().BeEmpty();

    private static IEnumerable<string> Defects(string name, string agent, string? copy)
    {
        if (copy is null)
        {
            return [$"{name} has no opencode copy"];
        }

        return Body(agent) == Body(copy) ? [] : [$"{name} differs from its opencode copy"];
    }

    private static string Body(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var afterFrontMatter = lines[0] == "---" ? lines.Skip(1).SkipWhile(line => line != "---").Skip(1) : lines;
        return string.Join('\n', afterFrontMatter);
    }
}

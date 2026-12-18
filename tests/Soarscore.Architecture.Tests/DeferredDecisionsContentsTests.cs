using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>The deferred-decisions index lists every section, in order.</summary>
public sealed class DeferredDecisionsContentsTests
{
    [Fact]
    public void The_contents_list_equals_the_section_headings()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoScan.Root, "kanban", "deferred-decisions.md"));

        Contents(lines).Should().NotBeEmpty();
        Contents(lines).Should().Equal(Headings(lines));
    }

    [Fact]
    public void Reads_the_bullets_after_the_marker_and_the_second_level_headings()
    {
        string[] lines = ["# T", "**Contents** — read", "`sed`", "", "- One", "- Two", "", "## One", "text", "### Not me", "## Two"];

        Contents(lines).Should().Equal("One", "Two");
        Headings(lines).Should().Equal("One", "Two");
    }

    [Fact]
    public void Finds_a_missing_or_reordered_entry()
    {
        string[] lines = ["**Contents**", "- Two", "- One", "", "## One", "## Two", "## Three"];

        Contents(lines).Should().NotEqual(Headings(lines));
    }

    private static List<string> Contents(string[] lines) =>
    [
        .. lines.SkipWhile(line => !line.StartsWith("**Contents**", StringComparison.Ordinal))
            .Skip(1)
            .SkipWhile(line => !line.StartsWith("- ", StringComparison.Ordinal))
            .TakeWhile(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line[2..].Trim()),
    ];

    private static List<string> Headings(string[] lines) =>
    [
        .. lines.Where(line => line.StartsWith("## ", StringComparison.Ordinal)).Select(line => line[3..].Trim()),
    ];
}

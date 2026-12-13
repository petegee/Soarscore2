using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>On the board the lane is the status, and technical debt holds only open items.</summary>
public sealed class BoardFormatTests
{
    private static readonly string[] OpenLanes = ["kanban/backlog", "kanban/in-progress", "kanban/blocked"];
    private static readonly string[] StatusLines = ["**Status:** done", "**Status:**"];
    private static readonly string[] NotStatusLines = ["The **Status:** line is banned.", "## Statuses"];
    private static readonly string[] BadDebtLines = ["- [x] Done.", "- Loose bullet.", "* [ ] Star.", "+ Plus."];
    private static readonly string[] GoodDebtLines = ["- [ ] Open.", "  - nested note", "continuation - text", "---"];

    [Fact]
    public void Open_stories_carry_no_status_line()
    {
        var stories = OpenLanes
            .SelectMany(lane => Directory.EnumerateFiles(Path.Combine(RepoScan.Root, lane), "*.md"))
            .ToList();

        stories.Should().NotBeEmpty();
        RepoScan.Report(stories.Where(path => File.ReadLines(path).Any(IsStatus)).Select(RepoScan.Relative)).Should().BeEmpty();
    }

    [Fact]
    public void Tech_debt_holds_only_open_checkbox_items()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoScan.Root, "kanban", "tech-debt.md"));

        lines.Should().NotBeEmpty();
        RepoScan.Report(lines.Where(IsBadDebt)).Should().BeEmpty();
    }

    [Fact]
    public void The_matchers_catch_violations()
    {
        StatusLines.Should().OnlyContain(line => IsStatus(line));
        BadDebtLines.Should().OnlyContain(line => IsBadDebt(line));
    }

    [Fact]
    public void The_matchers_ignore_look_alikes()
    {
        NotStatusLines.Should().NotContain(line => IsStatus(line));
        GoodDebtLines.Should().NotContain(line => IsBadDebt(line));
    }

    private static bool IsStatus(string line) => line.StartsWith("**Status:**", StringComparison.Ordinal);

    private static bool IsBadDebt(string line) =>
        (line.StartsWith("- ", StringComparison.Ordinal) && !line.StartsWith("- [ ] ", StringComparison.Ordinal))
        || line.StartsWith("* ", StringComparison.Ordinal)
        || line.StartsWith("+ ", StringComparison.Ordinal);
}

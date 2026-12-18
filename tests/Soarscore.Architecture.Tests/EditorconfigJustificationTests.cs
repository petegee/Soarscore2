using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Every analyser rule the editor config declines says why, in the paragraph that declines it.</summary>
public sealed partial class EditorconfigJustificationTests
{
    [Fact]
    public void Every_declined_rule_sits_in_a_paragraph_with_a_reason()
    {
        var text = File.ReadAllText(Path.Combine(RepoScan.Root, ".editorconfig"));

        Unexplained(text).Should().BeEmpty();
        Paragraphs(text).Count(paragraph => paragraph.Exists(Declines)).Should().BeGreaterThan(5, "the scan must see declined rules");
    }

    [Fact]
    public void The_cancellation_token_rule_is_on_for_production_code_with_a_reason()
    {
        var paragraph = Paragraphs(File.ReadAllText(Path.Combine(RepoScan.Root, ".editorconfig")))
            .Single(lines => lines.Exists(line => line.StartsWith("dotnet_diagnostic.MA0032.severity", StringComparison.Ordinal)));

        paragraph.Should().Contain("[src/**.cs]");
        paragraph.Should().Contain("dotnet_diagnostic.MA0032.severity = warning");
        paragraph.Should().Contain(line => line.StartsWith('#'));
    }

    [Theory]
    [InlineData("[*.cs]\ndotnet_diagnostic.CA1000.severity = none")]
    [InlineData("# why\n[*.cs]\ndotnet_diagnostic.CA1000.severity = silent\n\n[x]\nresharper_foo_highlighting = none")]
    [InlineData("[*.cs]\ndotnet_diagnostic.CA1000.severity = suggestion\n\n# why\n[x]\nroot = true")]
    [InlineData("[*.cs]\nresharper_foo_highlighting = suggestion")]
    public void Catches(string text) => Unexplained(text).Should().ContainSingle();

    [Theory]
    [InlineData("# why\n[*.cs]\ndotnet_diagnostic.CA1000.severity = none")]
    [InlineData("[*.cs]\n# why\ndotnet_diagnostic.CA1000.severity = silent\nresharper_foo_highlighting = none")]
    [InlineData("[*.cs]\ndotnet_diagnostic.CA1000.severity = warning\nresharper_foo_highlighting = warning")]
    public void Ignores(string text) => Unexplained(text).Should().BeEmpty();

    private static List<string> Unexplained(string text) =>
    [
        .. Paragraphs(text)
            .Where(paragraph => paragraph.Exists(Declines) && !paragraph.Exists(line => line.StartsWith('#')))
            .Select(paragraph => $"No reason for: {paragraph.First(Declines)}"),
    ];

    private static List<List<string>> Paragraphs(string text) =>
        text.Replace("\r", "", StringComparison.Ordinal).Split('\n')
            .Aggregate(new List<List<string>> { new() }, (paragraphs, line) =>
            {
                if (line.Trim().Length == 0)
                {
                    paragraphs.Add([]);
                }
                else
                {
                    paragraphs[^1].Add(line.Trim());
                }

                return paragraphs;
            });

    private static bool Declines(string line) => DeclinedRule.IsMatch(line);

    [GeneratedRegex(@"^(dotnet_diagnostic\.[^=\s]+\.severity|resharper_\w+_highlighting)\s*=\s*(none|silent|suggestion)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DeclinedRule { get; }
}

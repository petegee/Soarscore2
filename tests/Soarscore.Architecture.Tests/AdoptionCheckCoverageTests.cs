using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Every adoption check the code can raise is provoked by at least one test.</summary>
public sealed partial class AdoptionCheckCoverageTests
{
    [Fact]
    public void Every_adoption_check_in_code_is_asserted_by_a_test()
    {
        var raised = RepoScan.Sources("src").SelectMany(path => Raised(File.ReadAllText(path))).ToHashSet();
        var testText = string.Join('\n', RepoScan.Sources("tests").Select(File.ReadAllText));

        raised.Should().NotBeEmpty();
        RepoScan.Report(raised.Where(slug => !IsAsserted(slug, testText)))
            .Should().BeEmpty("an adoption check no test provokes is unproven");
    }

    [Fact]
    public void Reads_slugs_from_string_literals_only() =>
        Raised("""class A { string a = "class-definition.check-7.unit-mismatch"; } // class-definition.check-99.comment""")
            .Should().ContainSingle().Which.Should().Be("class-definition.check-7.unit-mismatch");

    [Fact]
    public void Accepts_a_full_slug_or_a_suffix_alone()
    {
        IsAsserted("class-definition.check-3.a-b", "Be(\"class-definition.check-3.a-b\")").Should().BeTrue();
        IsAsserted("class-definition.check-3.a-b", "[InlineData(\"a-b\")]").Should().BeTrue();
        IsAsserted("class-definition.check-3.a-b", "\"class-definition.check-3.other\"").Should().BeFalse();
    }

    // Tests may spell a slug whole or build it from the suffix, so either counts.
    private static bool IsAsserted(string slug, string testText) =>
        testText.Contains(slug, StringComparison.Ordinal)
        || testText.Contains($"\"{slug.Split('.')[^1]}\"", StringComparison.Ordinal);

    private static IEnumerable<string> Raised(string source) =>
        RepoScan.Parse(source).DescendantTokens()
            .Where(token => token.Parent is LiteralExpressionSyntax or InterpolatedStringTextSyntax)
            .SelectMany(token => Slug.Matches(token.ValueText))
            .Select(match => match.Value);

    [GeneratedRegex(@"class-definition\.check-[0-9]+\.[a-z0-9-]+")]
    private static partial Regex Slug { get; }
}

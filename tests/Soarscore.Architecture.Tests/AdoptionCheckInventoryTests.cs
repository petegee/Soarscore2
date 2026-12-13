using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>The architecture document calls its list of adoption checks complete; this holds it to that.</summary>
public sealed partial class AdoptionCheckInventoryTests
{
    [Fact]
    public void Every_adoption_check_in_code_is_in_the_documented_inventory()
    {
        var inCode = RepoScan.Sources("src").SelectMany(path => Raised(File.ReadAllText(path))).ToHashSet();
        var listed = Listed(File.ReadAllText(Path.Combine(RepoScan.Root, "docs", "high-level-architecture.md")));

        inCode.Should().NotBeEmpty();
        listed.Should().NotBeEmpty();
        string.Join(' ', inCode.Except(listed).Order()).Should().BeEmpty("the inventory claims to be complete");
    }

    [Fact]
    public void Reads_codes_from_string_literals_only()
    {
        Raised("""class A { string a = "class-definition.check-7.x", b = $"class-definition.check-12.{1}"; } // class-definition.check-99""")
            .Should().BeEquivalentTo([7, 12]);
        Raised("""class A { string a = "class-definition.ingestion.limits"; }""").Should().BeEmpty();
    }

    [Fact]
    public void Reads_numbers_from_the_inventory_section_only() =>
        Listed("1. before\n**Validated at adoption, before\n2. two\n5–6. *Retired*\nsee check 9\n### Next\n3. after")
            .Should().BeEquivalentTo([2, 5, 6]);

    private static IEnumerable<int> Raised(string source) =>
        RepoScan.Parse(source).DescendantTokens()
            .Where(token => token.Parent is LiteralExpressionSyntax or InterpolatedStringTextSyntax)
            .SelectMany(token => Code.Matches(token.ValueText))
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));

    private static HashSet<int> Listed(string markdown) =>
    [
        .. markdown.Split('\n')
            .SkipWhile(line => !line.StartsWith("**Validated at adoption", StringComparison.Ordinal))
            .TakeWhile(line => !line.StartsWith("### ", StringComparison.Ordinal))
            .Select(line => Item.Match(line))
            .Where(match => match.Success)
            .SelectMany(match => new[] { match.Groups[1], match.Groups[2] }.Where(group => group.Success))
            .Select(group => int.Parse(group.Value, CultureInfo.InvariantCulture)),
    ];

    [GeneratedRegex(@"class-definition\.check-([0-9]+)")]
    private static partial Regex Code { get; }

    // A list item, or a range such as "5–6." for retired numbers.
    [GeneratedRegex(@"^([0-9]+)(?:–([0-9]+))?\. ")]
    private static partial Regex Item { get; }
}

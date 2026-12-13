using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Code constructs the project rules out, found by syntax so words in strings and comments pass.</summary>
public sealed partial class ForbiddenSyntaxTests
{
    // Rounds through float on purpose, to reproduce GliderScore's 32-bit values.
    private const string FloatException = "tests/Soarscore.Acceptance.Tests/GliderscoreReplayTests.cs";

    private static readonly string[] AmbientMembers =
        ["DateTime.Now", "DateTime.UtcNow", "DateTime.Today", "DateTimeOffset.Now", "DateTimeOffset.UtcNow", "DateTimeOffset.Today", "Guid.NewGuid"];

    private static readonly string[] SkipArguments = ["Skip", "SkipWhen", "SkipUnless"];

    private static readonly char[] Qualifiers = ['.', ':'];

    [Fact]
    public void Production_code_takes_time_from_a_port_and_ids_from_version_7() =>
        Check(Ambient, RepoScan.Sources("src"));

    [Fact]
    public void Projections_are_inline_only() => Check(AsyncProjection, RepoScan.Sources());

    [Fact]
    public void No_code_uses_binary_floating_point() =>
        Check(Floating, RepoScan.Sources().Where(path => RepoScan.Relative(path) != FloatException));

    [Fact]
    public void No_test_is_skipped() => Check(Skipped, RepoScan.Sources());

    [Fact]
    public void No_scenario_is_ignored()
    {
        var features = RepoScan.Files("*.feature", "tests");
        features.Should().NotBeEmpty();

        RepoScan.Report(features.SelectMany(path => IgnoredTags(File.ReadAllText(path))
            .Select(line => $"{RepoScan.Relative(path)}:{line}"))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("class A { object M() => System.DateTimeOffset.UtcNow; }")]
    [InlineData("class A { object M() => global::System.Guid\n    .NewGuid(); }")]
    [InlineData("using System; class A { object M() => DateTime.Today; }")]
    public void Clock_catches(string source) => Ambient(RepoScan.Parse(source)).Should().ContainSingle();

    [Theory]
    [InlineData("""class A { string s = "DateTime.Now"; /* Guid.NewGuid() */ object M() => Guid.CreateVersion7(); }""")]
    [InlineData("class A { object M(System.TimeProvider clock) => clock.GetUtcNow(); }")]
    public void Clock_ignores(string source) => Ambient(RepoScan.Parse(source)).Should().BeEmpty();

    [Theory]
    [InlineData("class A { void M() => o.Add(p, ProjectionLifecycle.Async); }")]
    [InlineData("class A { void M() => o.Add(p, SnapshotLifecycle.Inline); }")]
    [InlineData("class A { void M() => services.AddMarten(x).AddAsyncDaemon(DaemonMode.Solo); }")]
    [InlineData("class A { void M() => o.Projections.Snapshot<Person>(l); }")]
    public void Projection_catches(string source) => AsyncProjection(RepoScan.Parse(source)).Should().ContainSingle();

    [Fact]
    public void Projection_ignores() =>
        AsyncProjection(RepoScan.Parse("class A { void M() { o.Add(p, ProjectionLifecycle.Inline); var s = x.Snapshot(); } }"))
            .Should().BeEmpty();

    [Theory]
    [InlineData("class A { double x; }")]
    [InlineData("class A { System.Single x; }")]
    [InlineData("class A { object M() => global::System.Double.Parse(\"1\"); }")]
    [InlineData("class A { object M(int a) => (float)a; }")]
    [InlineData("class A { object M() => 1.5; }")]
    [InlineData("class A { object M() => 1e3; }")]
    [InlineData("using System; class A { Double x; }")]
    [InlineData("using System; class A { object M() => Single.Parse(\"1\"); }")]
    public void Floating_catches(string source) => Floating(RepoScan.Parse(source)).Should().ContainSingle();

    [Fact]
    public void Floating_ignores() =>
        Floating(RepoScan.Parse("""class A { decimal x = 1.5m; int Double(int a) => a * 2; string s = "double 1.5"; /* float */ }"""))
            .Should().BeEmpty();

    [Fact]
    public void Floating_ignores_the_linq_member_named_Single() =>
        Floating(RepoScan.Parse("class A { object M(int[] a) => a.Single() + System.Linq.Enumerable.Single(a); }"))
            .Should().BeEmpty();

    [Theory]
    [InlineData("""class A { [Fact(Skip = "x")] void M() { } }""")]
    [InlineData("""class A { [Theory(SkipWhen = "x")] void M() { } }""")]
    [InlineData("""class A { [InlineData(1, SkipUnless = "x")] void M() { } }""")]
    [InlineData("""class A { void M() => Assert.Skip("x"); }""")]
    [InlineData("""class A { void M() => Xunit.Assert.SkipWhen(true, "x"); }""")]
    public void Skip_catches(string source) => Skipped(RepoScan.Parse(source)).Should().ContainSingle();

    [Fact]
    public void Skip_ignores() =>
        Skipped(RepoScan.Parse("""class A { [Fact] void M() => q.Skip(1); string s = "Skip = x"; }""")).Should().BeEmpty();

    [Fact]
    public void Ignored_tags_are_found_on_tag_lines_only()
    {
        IgnoredTags("Feature: f\n  @slow @Ignore\n  Scenario: s").Should().Equal(2);
        IgnoredTags("# @ignore\n  @ignored\n  Given an @ignore address").Should().BeEmpty();
    }

    private static void Check(Func<SyntaxNode, IEnumerable<SyntaxNode>> rule, IEnumerable<string> files) =>
        RepoScan.Report(files.SelectMany(path => rule(RepoScan.Parse(File.ReadAllText(path)))
            .Select(node => $"{RepoScan.Relative(path)}:{RepoScan.Line(node.GetLocation())} {node}"))).Should().BeEmpty();

    private static IEnumerable<int> IgnoredTags(string feature) =>
        feature.Split('\n')
            .Index()
            .Where(line => IgnoreTagLine.IsMatch(line.Item))
            .Select(line => line.Index + 1);

    // A tag line is one starting with "@"; the tag must stand alone on it.
    [GeneratedRegex(@"^\s*(@\S+\s+)*@ignore(\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex IgnoreTagLine { get; }

    // "global::System.DateTime.Now" reads as type "DateTime", member "Now".
    private static string TypeAndMember(MemberAccessExpressionSyntax access)
    {
        var type = access.Expression.ToString().Split(Qualifiers)[^1].Trim();
        return $"{type}.{access.Name.Identifier.Text}";
    }

    private static IEnumerable<SyntaxNode> Ambient(SyntaxNode root) =>
        root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(access => AmbientMembers.Contains(TypeAndMember(access), StringComparer.Ordinal));

    private static IEnumerable<SyntaxNode> AsyncProjection(SyntaxNode root) =>
        root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(access => TypeAndMember(access) == "ProjectionLifecycle.Async"
                || TypeAndMember(access).StartsWith("SnapshotLifecycle.", StringComparison.Ordinal)
                || (access.Parent is InvocationExpressionSyntax
                    && (access.Name.Identifier.Text == "AddAsyncDaemon" || access.Name is GenericNameSyntax { Identifier.Text: "Snapshot" })));

    private static IEnumerable<SyntaxNode> Floating(SyntaxNode root) =>
        root.DescendantNodes().Where(node => node switch
        {
            PredefinedTypeSyntax type => type.Keyword.IsKind(SyntaxKind.DoubleKeyword) || type.Keyword.IsKind(SyntaxKind.FloatKeyword),
            QualifiedNameSyntax or MemberAccessExpressionSyntax =>
                node.ToString().Replace("global::", "", StringComparison.Ordinal) is "System.Double" or "System.Single",
            IdentifierNameSyntax { Identifier.Text: "Double" or "Single" } name => !IsMemberName(name),
            LiteralExpressionSyntax literal => Convert.GetTypeCode(literal.Token.Value) is TypeCode.Double or TypeCode.Single,
            _ => false,
        });

    // "x.Single()" names a member; a bare "Single" or "Double" names the type.
    private static bool IsMemberName(IdentifierNameSyntax name) => name.Parent switch
    {
        MemberAccessExpressionSyntax access => access.Name == name,
        QualifiedNameSyntax qualified => qualified.Right == name,
        _ => false,
    };

    private static IEnumerable<SyntaxNode> Skipped(SyntaxNode root) =>
        root.DescendantNodes().Where(node => node switch
        {
            AttributeArgumentSyntax argument => SkipArguments.Contains(argument.NameEquals?.Name.Identifier.Text, StringComparer.Ordinal),
            MemberAccessExpressionSyntax access => TypeAndMember(access).StartsWith("Assert.", StringComparison.Ordinal)
                && SkipArguments.Contains(access.Name.Identifier.Text, StringComparer.Ordinal),
            _ => false,
        });
}

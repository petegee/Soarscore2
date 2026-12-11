using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Every silenced analyser finding says why.</summary>
public sealed class SuppressionJustificationTests
{
    [Fact]
    public void Every_suppression_states_why() =>
        RepoScan.Report(RepoScan.Sources().SelectMany(path => Unjustified(File.ReadAllText(path))
            .Select(hit => $"{RepoScan.Relative(path)}:{hit}"))).Should().BeEmpty();

    [Theory]
    [InlineData("""[SuppressMessage("a", "b")] class A { }""")]
    [InlineData("""[System.Diagnostics.CodeAnalysis.SuppressMessageAttribute("a", "b", Justification = "  ")] class A { }""")]
    [InlineData("class A {\n#pragma warning disable CA1000\n}")]
    [InlineData("class A {\n// ReSharper disable once Foo\nint x;\n}")]
    public void Catches(string source) => Unjustified(source).Should().ContainSingle();

    [Theory]
    [InlineData("""[SuppressMessage("a", "b", Justification = "why")] class A { }""")]
    [InlineData("""class A { string s = "#pragma warning disable"; /* [SuppressMessage("a","b")] */ }""")]
    [InlineData("class A {\n#pragma warning disable CA1000 // why\n#pragma warning restore CA1000\n}")]
    [InlineData("class A {\n// The wire format is nullable.\n// ReSharper disable once Foo\nint x;\n}")]
    [InlineData("class A {\n// ReSharper disable once Foo -- why\nint x;\n}")]
    [InlineData("class A {\n// ReSharper restore Foo\nint x;\n}")]
    public void Ignores(string source) => Unjustified(source).Should().BeEmpty();

    private static List<string> Unjustified(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var root = RepoScan.Parse(source);
        var lines = source.Split('\n').Select(line => line.Trim()).ToArray();

        bool CommentAbove(Location location)
        {
            var above = RepoScan.Line(location) - 2;
            return above >= 0 && lines[above].StartsWith("//", StringComparison.Ordinal)
                && !lines[above].Contains("ReSharper", StringComparison.Ordinal);
        }

        var attributes = root.DescendantNodes().OfType<AttributeSyntax>()
            .Where(a => a.Name.ToString().Split('.')[^1] is "SuppressMessage" or "SuppressMessageAttribute")
            .Where(a => !(a.ArgumentList?.Arguments.Any(x => x.NameEquals?.Name.Identifier.Text == "Justification"
                && x.Expression.ToString().Trim('"', '$', '@').Trim().Length > 0) ?? false))
            .Select(a => $"{RepoScan.Line(a.GetLocation())} SuppressMessage");

        var trivia = root.DescendantTrivia(descendIntoTrivia: true).ToList();

        var pragmas = trivia.Select(t => t.GetStructure()).OfType<PragmaWarningDirectiveTriviaSyntax>()
            .Where(p => p.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
            .Where(p => !p.ToFullString().Contains("//", StringComparison.Ordinal) && !CommentAbove(p.GetLocation()))
            .Select(p => $"{RepoScan.Line(p.GetLocation())} pragma");

        var resharper = trivia.Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia))
            .Where(t => t.ToString().TrimStart('/', ' ').StartsWith("ReSharper disable", StringComparison.Ordinal))
            .Where(t => !t.ToString().Contains(" -- ", StringComparison.Ordinal) && !CommentAbove(t.GetLocation()))
            .Select(t => $"{RepoScan.Line(t.GetLocation())} ReSharper");

        return [.. attributes, .. pragmas, .. resharper];
    }
}

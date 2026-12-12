using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Comments stay short and state their own reason; there is no baseline.</summary>
public sealed partial class CommentRuleTests
{
    private const int MaxWordedLines = 2;

    [Fact]
    public void No_comment_runs_past_two_lines() =>
        Check(source => LongBlocks(source).Select(line => $"{line}"));

    [Fact]
    public void No_comment_points_at_the_board_the_docs_or_a_line() =>
        Check(source => PointerLines(RepoScan.Parse(source)).Select(hit => $"{hit.Line}"));

    [Theory]
    [InlineData("// a\n// b\n// c\nclass A;")]
    [InlineData("/* a\n b\n c */\nclass A;")]
    [InlineData("/** a\n * b\n * c\n */\nclass A;")]
    [InlineData("/// <summary>\n/// a\n/// b\n/// c\n/// </summary>\nclass A;")]
    [InlineData("class A\n{\n    int x; // a\n           // b\n           // c\n}")]
    [InlineData("// a\n//\n// b\n// c\nclass A;")]
    [InlineData("// a\n// b\n\n// c\nclass A;")]
    public void Length_catches(string source) => LongBlocks(source).Should().ContainSingle();

    [Theory]
    [InlineData("// a\n// b\nclass A;")]
    [InlineData("/// <summary>\n/// a\n/// b\n/// </summary>\nclass A;")]
    [InlineData("// a\n// b\n\nint x;\n// c\nclass A;")]
    [InlineData("class A\n{\n    int x; // a\n    int y; // b\n    int z; // c\n}")]
    [InlineData("// a\n// b\n// ReSharper disable once All\nclass A;")]
    [InlineData("class A { string s = \"\"\"\n// a\n// b\n// c\n\"\"\"; }")]
    public void Length_ignores(string source) => LongBlocks(source).Should().BeEmpty();

    [Theory]
    [InlineData("// see WI-3\nclass A;")]
    [InlineData("/* TODO tidy */ class A;")]
    [InlineData("/// <summary>As LADR docs/ladr/x.md says.</summary>\nclass A;")]
    [InlineData("class A\n{\n    int x; // kanban/backlog/y\n}")]
    [InlineData("// mirrors Foo.cs:12\nclass A;")]
    [InlineData("// audit in smaller-items.md\nclass A;")]
    [InlineData("// see AGENTS.md\nclass A;")]
    public void Pointers_catch(string source) => PointerLines(RepoScan.Parse(source)).Should().ContainSingle();

    [Theory]
    [InlineData("""class A { string s = "docs/ladr/x.md WI-3 TODO"; }""")]
    [InlineData("// F5J 5.5.11.12 b: flight time is truncated to the whole second.\nclass A;")]
    [InlineData("// A todo list is not a marker. WITH-3 and NZ.7.4(d)(iii) are fine.\nclass A;")]
    [InlineData("// Reads appsettings.json, the generated index.md block and README.md.\nclass A;")]
    public void Pointers_ignore(string source) => PointerLines(RepoScan.Parse(source)).Should().BeEmpty();

    private static void Check(Func<string, IEnumerable<string>> scan) =>
        RepoScan.Report(RepoScan.Sources().SelectMany(path =>
            scan(File.ReadAllText(path)).Select(line => $"{RepoScan.Relative(path)}:{line}"))).Should().BeEmpty();

    private static IEnumerable<SyntaxTrivia> Comments(SyntaxNode root) =>
        root.DescendantTrivia(descendIntoTrivia: false).Where(t =>
            t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));

    private static IEnumerable<(int Line, string Text)> PointerLines(SyntaxNode root) =>
        Comments(root).SelectMany(t => t.ToFullString().TrimEnd('\r', '\n').Split('\n')
            .Select((text, i) => (Line: t.GetLocation().GetLineSpan().StartLinePosition.Line + 1 + i, Text: text)))
            .Where(x => Pointer.IsMatch(x.Text));

    // A block is comments on adjacent or blank-separated lines; a trailing comment starts its own.
    private static List<int> LongBlocks(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var lines = source.Split('\n');
        var blocks = new List<(int First, int Last, int Words)>();

        foreach (var trivia in Comments(RepoScan.Parse(source)))
        {
            var first = trivia.GetLocation().GetLineSpan().StartLinePosition.Line;
            var trailing = source[(source.LastIndexOf('\n', Math.Max(trivia.SpanStart - 1, 0)) + 1)..trivia.SpanStart].Trim().Length > 0;

            foreach (var (text, i) in trivia.ToFullString().TrimEnd('\r', '\n').Split('\n').Select((text, i) => (text, i)))
            {
                var line = first + i;
                var words = Wordless.IsMatch(text) || Directive.IsMatch(text) ? 0 : 1;
                var joins = !(trailing && i == 0) && blocks.Count > 0
                    && (line <= blocks[^1].Last + 1 || lines[(blocks[^1].Last + 1)..line].All(string.IsNullOrWhiteSpace));

                if (joins)
                {
                    blocks[^1] = (blocks[^1].First, line, blocks[^1].Words + words);
                }
                else
                {
                    blocks.Add((line, line, words));
                }
            }
        }

        return [.. blocks.Where(b => b.Words > MaxWordedLines).Select(b => b.First + 1)];
    }

    [GeneratedRegex(@"^\s*(?:///|//|/\*+|\*+(?!/))?\s*(?:</?[a-z]+[^>]*>\s*)*(?:\*+/)?\s*$")]
    private static partial Regex Wordless { get; }

    [GeneratedRegex(@"^\s*(?://|/\*)?\s*ReSharper (?:disable|restore)\b")]
    private static partial Regex Directive { get; }

    [GeneratedRegex(@"\bWI-?[0-9]|\bTODO\b|\bdocs/|\bkanban/|[a-z0-9]+[-_][a-z0-9_-]*\.md\b|\bAGENTS\.md\b|\.cs:[0-9]")]
    private static partial Regex Pointer { get; }
}

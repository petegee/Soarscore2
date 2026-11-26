// `for (var i = ...)` loops invite off-by-one and mutation mistakes that
// Select/Where/Aggregate or foreach rule out by construction. This is a syntax
// scan of src/, tools/ and tests/: every `for` statement must be listed in
// for-loop-allowlist.txt (one `path::member` line per loop). The list can only
// shrink: a listed loop that no longer exists fails the test, so removing a
// loop forces its entry out.

using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class ForLoopTests
{
    private static readonly string[] ScannedFolders = ["src", "tools", "tests"];

    [Fact]
    public void Every_for_loop_is_on_the_allowlist()
    {
        var unlisted = Surplus(Occurrences(RepositoryRoot()), Allowlist());

        string.Join('\n', unlisted).Should().BeEmpty(
            "a for loop is a smell: use Select/Where/Aggregate or other LINQ, else foreach. "
            + "Only a genuinely index-driven loop belongs on for-loop-allowlist.txt.");
    }

    [Fact]
    public void The_allowlist_holds_no_stale_entries()
    {
        var stale = Surplus(Allowlist(), Occurrences(RepositoryRoot()));

        string.Join('\n', stale).Should().BeEmpty("a converted loop must also come off for-loop-allowlist.txt");
    }

    [Fact]
    public void The_scan_finds_for_statements_in_source_text()
    {
        const string sample = "class A { void M() { for (var i = 0; i < 3; i++) { } foreach (var x in new int[0]) { } } }";
        var loops = CSharpSyntaxTree.ParseText(sample, cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<ForStatementSyntax>().ToList();

        loops.Should().ContainSingle();
        MemberName(loops[0]).Should().Be("M");
    }

    [Fact]
    public void The_scan_reaches_real_source_files()
    {
        SourceFiles(RepositoryRoot()).Should().HaveCountGreaterThan(50, "src/ and tools/ hold the product's and its tests' C#");
    }

    // Multiset difference: two loops in one member need two allowlist lines.
    private static IEnumerable<string> Surplus(IEnumerable<string> entries, IEnumerable<string> covered)
    {
        var coveredCounts = covered.GroupBy(entry => entry).ToDictionary(group => group.Key, group => group.Count());

        return entries
            .GroupBy(entry => entry)
            .SelectMany(group => group.Skip(coveredCounts.GetValueOrDefault(group.Key)));
    }

    private static List<string> Occurrences(string root) =>
    [
        .. SourceFiles(root)
            .SelectMany(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), cancellationToken: TestContext.Current.CancellationToken)
                .GetRoot(TestContext.Current.CancellationToken)
                .DescendantNodes().OfType<ForStatementSyntax>()
                .Select(loop => $"{Path.GetRelativePath(root, path).Replace('\\', '/')}::{MemberName(loop)}"))
            .Order(StringComparer.Ordinal),
    ];

    private static string MemberName(SyntaxNode node) =>
        node.Ancestors().Select(MemberLabel).FirstOrDefault(label => label is not null) ?? "<unknown>";

    private static string? MemberLabel(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax method => method.Identifier.Text,
        ConstructorDeclarationSyntax constructor => constructor.Identifier.Text,
        LocalFunctionStatementSyntax local => local.Identifier.Text,
        PropertyDeclarationSyntax property => property.Identifier.Text,
        OperatorDeclarationSyntax op => $"operator {op.OperatorToken.Text}",
        _ => null,
    };

    private static List<string> Allowlist() =>
    [
        .. File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "for-loop-allowlist.txt"))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Order(StringComparer.Ordinal),
    ];

    private static List<string> SourceFiles(string root) =>
    [
        .. ScannedFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !IsBuildOutput(path)),
    ];

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Soarscore.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException(
                   $"Walked up from '{AppContext.BaseDirectory}' without finding Soarscore.sln.");
    }
}

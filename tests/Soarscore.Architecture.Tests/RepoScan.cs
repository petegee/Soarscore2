using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Finds and parses the repository files the source-scanning rules read.</summary>
internal static class RepoScan
{
    private static readonly string[] CodeFolders = ["src", "tools", "tests"];

    public static string Root { get; } = FindRoot();

    /// <summary>Hand-written C# under the given folders, or all code folders; never empty.</summary>
    public static List<string> Sources(params string[] folders)
    {
        var sources = Files("*.cs", folders.Length == 0 ? CodeFolders : folders)
            .Where(path => !path.EndsWith(".feature.cs", StringComparison.Ordinal))
            .ToList();

        sources.Should().NotBeEmpty("a scan that sees no files proves nothing");
        return sources;
    }

    public static List<string> Files(string pattern, params string[] folders) =>
    [
        .. folders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Root, folder), pattern, SearchOption.AllDirectories))
            .Where(path => !Relative(path).Split('/').Any(part => part is "bin" or "obj"))
            .Order(StringComparer.Ordinal),
    ];

    public static string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    public static SyntaxNode Parse(string source) =>
        CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);

    public static int Line(Location location) => location.GetLineSpan().StartLinePosition.Line + 1;

    public static string Report(IEnumerable<string> violations) => string.Join('\n', violations.Order(StringComparer.Ordinal));

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Soarscore.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Soarscore.sln not found.");
    }
}

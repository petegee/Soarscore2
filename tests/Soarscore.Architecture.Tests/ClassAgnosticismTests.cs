// A source scan guarding the core law, as type rules and reflection cannot see a class name in a
// string literal or switch arm. Comments are stripped (citing F3K.7 is fine); no allowlist.

using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed partial class ClassAgnosticismTests
{
    [Fact]
    public void No_production_code_names_a_specific_competition_class()
    {
        var root = SourceRoot();

        Scan(ProductionSourceFiles(), root).Should().BeEmpty(
            "the core system must not know about any specific competition class (AGENTS.md). "
            + "All variance between classes belongs in the data-driven Competition Class "
            + "definition, which the core reads generically. A rule reference in a *comment* "
            + "is fine and is stripped before this check; a class name in code is not.");
    }

    // Guards against the scan passing on zero files: the unstripped corpus must contain
    // class names, which proves the scanner is reading the real tree.
    [Fact]
    public void The_scan_reaches_real_source_files()
    {
        var files = ProductionSourceFiles().ToList();

        files.Should().HaveCountGreaterThan(20, "src/ holds four projects' worth of C#");

        files.Select(File.ReadAllText)
            .Any(text => ClassNames.IsMatch(text))
            .Should()
            .BeTrue("class names appear in rule-reference comments throughout src/; "
                    + "if none is found, the scan is not reading what it thinks it is");
    }

    // Plants the leak shapes (a class token inside an identifier, a family prefix in a string)
    // outside src/ and asserts the same matcher reports both, so green means something.
    [Fact]
    public void The_scan_catches_a_class_token_in_an_identifier_and_a_string_literal()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(), $"soarscore-class-agnosticism-selftest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDirectory);

        try
        {
            var sample = Path.Combine(tempDirectory, "Sample.cs");
            File.WriteAllText(sample, """
                public static class Sample
                {
                    public static bool isF5J;

                    public bool Check(string value) => value.StartsWith("f5");
                }
                """);

            Scan([sample], tempDirectory).Should().Contain(
                    offender => offender.Contains("Sample.cs:3", StringComparison.Ordinal)
                        && offender.Contains("'F5J'", StringComparison.Ordinal),
                    "the token folded into the identifier is a class reference in code")
                .And.Contain(
                    offender => offender.Contains("Sample.cs:5", StringComparison.Ordinal)
                        && offender.Contains("'f5'", StringComparison.Ordinal),
                    "the family prefix inside the string literal is a class reference in code");
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private static IEnumerable<string> ProductionSourceFiles() =>
        Directory.EnumerateFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                           && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    /// <summary>src/ only: SeedData is where class names belong, and tests/ names
    /// classes to build fixtures.</summary>
    private static string SourceRoot() => Path.Combine(RepositoryRoot(), "src");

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

    /// <summary>Replaces comment bodies with whitespace, keeping newlines,
    /// so reported line numbers still match the file on disk.</summary>
    private static string StripComments(string source) =>
        CommentSyntax.Replace(source, match =>
            string.Concat(match.Value.Select(c => c == '\n' ? '\n' : ' ')));

    /// <summary>A pure function over explicit paths, so the production test and the
    /// planted-sample self-test drive one matcher.</summary>
    private static List<string> Scan(IEnumerable<string> files, string rootForDisplay)
    {
        var offenders = new List<string>();

        foreach (var file in files)
        {
            var code = StripComments(File.ReadAllText(file));

            foreach (Match match in ClassNames.Matches(code))
            {
                var line = code.Take(match.Index).Count(c => c == '\n') + 1;
                offenders.Add($"{Path.GetRelativePath(rootForDisplay, file)}:{line} — '{match.Value}'");
            }
        }

        return offenders;
    }

    // Caseless substrings with no word boundaries: a leak reads as `isF5J` or StartsWith("f5").
    // A genuine code hit on an English word would be a design conversation, not a suppression.
    [GeneratedRegex("f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClassNames { get; }

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex CommentSyntax { get; }
}

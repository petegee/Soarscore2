// Guards AGENTS.md's core architectural law — "the core system must not know
// about any specific competition class", stated there as "not a style
// preference". Before this test the law was held by convention only, with
// nothing to catch a regression.
//
// This test is a source scan, not an ArchUnitNET rule or a reflection test,
// because neither of those can see what actually leaks: a string literal or a
// switch arm naming a class. ArchUnitNET reasons over types and dependencies;
// reflection over a built assembly has already discarded the distinction
// between "F3K" the comment and "F3K" the branch.
//
// Comments are stripped before matching, and that is what makes the test
// viable rather than noisy. A comment citing `F3K.7` next to class-agnostic
// code is documentation of *why* the generic code is shaped as it is — it is
// the good case, and there are twenty of them in src/ today. What the law
// forbids is the core reading a class name at runtime.
//
// There is deliberately no allowlist. A legitimate hit outside a comment would
// be a design conversation, not a suppression.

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

    // Without this, the test above would pass just as happily against zero
    // files — a broken source-root walk, a moved directory, a change to the
    // build layout. Asserting that the unstripped corpus *does* contain class
    // names is what proves the scanner is reading the real tree.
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

    // rem_scoring-test-coverage-gaps.md WI-3. The scan above is green, but
    // green proves nothing on its own — a matcher that never matched anything
    // would be just as green. This self-test plants the leak shapes the law
    // must catch (a class token folded into an identifier, `isF5J`; a family
    // prefix inside a string literal, `StartsWith("f5")`) into a temporary file
    // OUTSIDE src/ and asserts the scan reports both. The sample lives outside
    // the scanned tree so the production test cannot see it, and the scan is a
    // pure function over explicit paths (architect audit A-1) so the self-test
    // drives the exact matcher the production test uses — no separate regex.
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

    /// <summary>
    /// src/ only. tools/Soarscore.SeedData is where class names belong — it is
    /// the corpus of class definitions, the very data the core must stay
    /// ignorant of — and tests/ names classes to build fixtures.
    /// </summary>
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

    /// <summary>
    /// Replaces comment bodies with equivalent whitespace rather than deleting
    /// them, so reported line numbers still match the file on disk. Newlines
    /// inside block comments are preserved for the same reason.
    /// </summary>
    private static string StripComments(string source) =>
        CommentSyntax.Replace(source, match =>
            string.Concat(match.Value.Select(c => c == '\n' ? '\n' : ' ')));

    /// <summary>
    /// The scan as a pure function over explicit file paths (architect audit
    /// A-1): the production test hands it src/'s real files, the WI-3 self-test
    /// hands it a planted sample outside src/, and both drive this one matcher.
    /// </summary>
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

    // rem_scoring-test-coverage-gaps.md WI-3 (audit A-1): caseless substrings,
    // no word boundaries — a class reference leaks as `isF5J` or
    // StartsWith("f5") just as surely as as a whole word, and `f3`/`f5`
    // are the family prefixes the shorter class codes fold into. Comments are
    // stripped before matching (see StripComments), and measured on this tree
    // the rule finds zero matches in src/, so the stricter form is safe today.
    // The residual risk is English words (`ales` inside `NullCoalescing`,
    // `radian` inside `radians`) — those live in comments, which are stripped;
    // a genuine code hit would be a design conversation, not a suppression.
    [GeneratedRegex("f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClassNames { get; }

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex CommentSyntax { get; }
}

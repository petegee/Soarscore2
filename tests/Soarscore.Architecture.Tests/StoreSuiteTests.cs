using AwesomeAssertions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>A backend is proven only when the store-backed suites run on it unchanged.</summary>
public sealed class StoreSuiteTests
{
    private static readonly string[] Backends = ["PostgresFixture", "SqliteFixture"];

    [Fact]
    public void Store_backed_tests_run_on_both_backends_and_tag_the_PostgreSQL_run()
    {
        var classes = RepoScan.Sources("tests/Soarscore.Infrastructure.Tests")
            .SelectMany(path => Classes(File.ReadAllText(path)))
            .ToList();

        classes.Should().Contain(type => IsSuite(type));
        classes.Should().Contain(type => Uses(type, "PostgresFixture"));
        RepoScan.Report(Defects(classes)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("class P(PostgresFixture f) : T<PostgresFixture>(f);")]
    [InlineData("abstract class T<TFixture> where TFixture : IStoreFixture; class S : T<SqliteFixture>;")]
    [InlineData("class Lone : IClassFixture<PostgresFixture>;")]
    [InlineData("[Collection(\"pg\")] class Lone(PostgresFixture f);")]
    public void Catches(string source) => Defects(Classes(source)).Should().ContainSingle();

    [Fact]
    public void Ignores_a_complete_pair_and_a_SQLite_only_helper() =>
        Defects(Classes("""
            abstract class T<TFixture> where TFixture : IStoreFixture;
            [Xunit.Trait("Category", "Storage")] class P : T<PostgresFixture>;
            class S : T<SqliteFixture>;
            class Helper : IClassFixture<SqliteFixture>;
            """)).Should().BeEmpty();

    private static List<ClassDeclarationSyntax> Classes(string source) =>
        [.. RepoScan.Parse(source).DescendantNodes().OfType<ClassDeclarationSyntax>()];

    private static bool Uses(ClassDeclarationSyntax type, string fixture) =>
        (type.BaseList?.Types.Any(b => b.ToString().Contains($"<{fixture}>", StringComparison.Ordinal)) ?? false)
        || (type.ParameterList?.Parameters.Any(p => p.Type?.ToString() == fixture) ?? false);

    private static bool IsSuite(ClassDeclarationSyntax type) =>
        type.Modifiers.Any(m => m.Text == "abstract")
        && type.ConstraintClauses.Any(w => w.ToString().Contains("IStoreFixture", StringComparison.Ordinal));

    private static bool Tagged(ClassDeclarationSyntax type) =>
        type.AttributeLists.SelectMany(list => list.Attributes)
            .Any(a => a.ArgumentList?.Arguments.ToString().Replace(" ", "", StringComparison.Ordinal) == "\"Category\",\"Storage\"");

    private static IEnumerable<string> Defects(List<ClassDeclarationSyntax> classes)
    {
        var untagged = classes.Where(type => Uses(type, "PostgresFixture") && !Tagged(type))
            .Select(type => $"{type.Identifier.Text} needs PostgreSQL but is not tagged Category=Storage");

        var unpaired = classes.Where(IsSuite).SelectMany(suite => Backends
            .Where(fixture => !classes.Exists(type => type.BaseList?.Types.Any(b =>
                b.ToString().StartsWith($"{suite.Identifier.Text}<{fixture}>", StringComparison.Ordinal)) ?? false))
            .Select(fixture => $"{suite.Identifier.Text} is not run with {fixture}"));

        return untagged.Concat(unpaired);
    }
}

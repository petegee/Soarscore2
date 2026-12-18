using System.Xml.Linq;
using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>A production project references only other production projects.</summary>
public sealed class SourceProjectReferenceTests
{
    [Fact]
    public void Every_project_reference_in_src_resolves_under_src()
    {
        var projects = RepoScan.Files("*.csproj", "src");
        projects.Should().NotBeEmpty();

        var references = projects
            .SelectMany(path => Includes(File.ReadAllText(path)).Select(include => (Folder: Path.GetDirectoryName(RepoScan.Relative(path))!, Include: include)))
            .ToList();
        references.Should().NotBeEmpty();

        RepoScan.Report(references.Where(r => IsOutsideSrc(RepoScan.Root, r.Folder, r.Include)).Select(r => $"{r.Folder} references {r.Include}"))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("src/A", """<Project><ItemGroup><ProjectReference Include="..\..\tests\T\T.csproj" /></ItemGroup></Project>""")]
    [InlineData("src/A", """<Project><ItemGroup><ProjectReference Include="..\..\tools\X\X.csproj" /></ItemGroup></Project>""")]
    [InlineData("src/A", """<Project><ItemGroup><ProjectReference Include="../../tools/X/X.csproj" /></ItemGroup></Project>""")]
    [InlineData("src/A", """<Project><ItemGroup><ProjectReference Include="..\..\srcx\X\X.csproj" /></ItemGroup></Project>""")]
    public void Catches(string folder, string project) => Escaping("/repo", folder, project).Should().ContainSingle();

    [Fact]
    public void Catches_a_reference_in_a_project_with_an_xmlns() =>
        Escaping("/repo", "src/A", """<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003"><ItemGroup><ProjectReference Include="..\..\tests\T\T.csproj" /></ItemGroup></Project>""")
            .Should().ContainSingle();

    [Fact]
    public void Ignores_references_that_stay_in_src() =>
        Escaping("/repo", "src/A", """<Project><ItemGroup><ProjectReference Include="..\B\B.csproj" /><PackageReference Include="x" /></ItemGroup></Project>""")
            .Should().BeEmpty();

    private static IEnumerable<string> Escaping(string root, string folder, string project) =>
        Includes(project).Where(include => IsOutsideSrc(root, folder, include)).Select(include => $"{folder} references {include}");

    private static IEnumerable<string> Includes(string project) =>
        XDocument.Parse(project).Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(reference => (string)reference.Attribute("Include")!);

    private static bool IsOutsideSrc(string root, string folder, string include) =>
        !Resolve(root, folder, include).StartsWith(Path.Combine(root, "src") + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static string Resolve(string root, string folder, string include) =>
        Path.GetFullPath(Path.Combine(root, folder, include.Replace('\\', '/')));
}

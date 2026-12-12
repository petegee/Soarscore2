using System.Xml.Linq;
using AwesomeAssertions;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Which project may declare which reference, and which libraries none may use.</summary>
public sealed class DependencyPlacementTests
{
    private const string AllowedSwashbuckle = "Swashbuckle.AspNetCore.SwaggerUI";

    private static readonly string[] Stores = ["Marten", "Fisher", "Npgsql", "Sqlite"];

    private static readonly string[] Rejected =
    [
        "MediatR", "WolverineFx", "Wolverine", "AutoMapper", "FluentValidation", "FluentAssertions", "Shouldly",
        "Moq", "Alba", "NetArchTest.Rules", "Newtonsoft.Json", "Swashbuckle", "NSwag", "Scalar",
        "Microsoft.EntityFrameworkCore", "Serilog", "Autofac", "Lamar", "FsCheck", "SpecFlow", "coverlet",
        "ReportGenerator", "EventStore.Client", "KurrentDB.Client", "NRules", "RulesEngine", "FastEndpoints",
        "Aspire", "LanguageExt", "CSharpFunctionalExtensions",
    ];

    [Fact]
    public void Each_project_declares_only_what_its_layer_may()
    {
        var projects = Projects();

        RepoScan.Report(projects.SelectMany(path => Misplaced(Path.GetFileNameWithoutExtension(path), XDocument.Load(path))))
            .Should().BeEmpty();
    }

    [Fact]
    public void No_rejected_library_is_referenced()
    {
        var files = Projects()
            .Concat(RepoScan.Files("Directory.*.props", "src", "tools", "tests"))
            .Concat(Directory.EnumerateFiles(RepoScan.Root, "Directory.*.props"));

        RepoScan.Report(files.SelectMany(path => Banned(XDocument.Load(path))
            .Select(name => $"{RepoScan.Relative(path)}: {name}"))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Soarscore.Domain", """<P><PackageReference Include="Polly"/></P>""")]
    [InlineData("Soarscore.Domain", """<P><ProjectReference Include="..\X\X.csproj"/></P>""")]
    [InlineData("Soarscore.Domain", """<P><FrameworkReference Include="Microsoft.AspNetCore.App"/></P>""")]
    [InlineData("Soarscore.Application", """<P><PackageReference Include="Polly"/></P>""")]
    [InlineData("Soarscore.Api", """<P><PackageReference Include="Marten"/></P>""")]
    [InlineData("Soarscore.SeedData", """<P><PackageReference Include="npgsql"/></P>""")]
    [InlineData("Soarscore.Api", """<P><PackageReference Include="SQLitePCLRaw.core"/></P>""")]
    [InlineData("Soarscore.Domain.Tests", """<P><ProjectReference Include="..\..\src\Soarscore.Infrastructure\Soarscore.Infrastructure.csproj"/></P>""")]
    [InlineData("Soarscore.Application.Tests", """<P><PackageReference Include="Testcontainers.PostgreSql"/></P>""")]
    [InlineData("Soarscore.Application.Tests", """<P><PackageReference Include="Microsoft.AspNetCore.Mvc.Testing"/></P>""")]
    public void Placement_catches(string project, string xml) => Misplaced(project, XDocument.Parse(xml)).Should().NotBeEmpty();

    [Theory]
    [InlineData("Soarscore.Domain", """<P><!-- <PackageReference Include="Polly"/> --><InternalsVisibleTo Include="X"/></P>""")]
    [InlineData("Soarscore.Infrastructure", """<P><PackageReference Include="Marten"/></P>""")]
    [InlineData("Soarscore.Infrastructure.Tests", """<P><PackageReference Include="Fisher"/></P>""")]
    [InlineData("Soarscore.Application", """<P><ProjectReference Include="../Soarscore.Domain/Soarscore.Domain.csproj"/></P>""")]
    public void Placement_ignores(string project, string xml) => Misplaced(project, XDocument.Parse(xml)).Should().BeEmpty();

    [Theory]
    [InlineData("""<P><PackageReference Include="serilog.AspNetCore"/></P>""")]
    [InlineData("""<P><PackageVersion Include="Moq"/></P>""")]
    [InlineData("""<P><GlobalPackageReference Include="coverlet.collector"/></P>""")]
    [InlineData("""<P><PackageReference Include="Swashbuckle.AspNetCore.SwaggerGen"/></P>""")]
    public void Rejected_catches(string xml) => Banned(XDocument.Parse(xml)).Should().ContainSingle();

    [Theory]
    [InlineData("""<P><PackageReference Include="MoqLike"/><!-- Moq --></P>""")]
    [InlineData("""<P><PackageReference Include="Swashbuckle.AspNetCore.SwaggerUI"/></P>""")]
    public void Rejected_ignores(string xml) => Banned(XDocument.Parse(xml)).Should().BeEmpty();

    private static List<string> Projects()
    {
        var projects = RepoScan.Files("*.csproj", "src", "tools", "tests");
        projects.Should().NotBeEmpty();
        return projects;
    }

    private static IEnumerable<string> References(XDocument file, params string[] kinds) =>
        file.Descendants()
            .Where(element => kinds.Contains(element.Name.LocalName, StringComparer.Ordinal))
            .Select(element => (string?)element.Attribute("Include") ?? "")
            .Where(name => name.Length > 0);

    private static IEnumerable<string> Banned(XDocument file) =>
        References(file, "PackageReference", "PackageVersion", "GlobalPackageReference")
            .Where(name => !name.Equals(AllowedSwashbuckle, StringComparison.OrdinalIgnoreCase)
                && Rejected.Any(banned => name.Equals(banned, StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith(banned + ".", StringComparison.OrdinalIgnoreCase)));

    private static IEnumerable<string> Misplaced(string project, XDocument xml)
    {
        var packages = References(xml, "PackageReference").ToList();
        var projects = References(xml, "ProjectReference")
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
            .ToList();
        var all = packages.Concat(References(xml, "FrameworkReference", "Reference")).Concat(projects);

        var wrong = project switch
        {
            "Soarscore.Domain" => all,
            "Soarscore.Application" => all.Where(name => name != "Soarscore.Domain"),
            "Soarscore.Infrastructure" or "Soarscore.Infrastructure.Tests" or "Soarscore.Acceptance.Tests" => [],
            "Soarscore.Domain.Tests" or "Soarscore.Application.Tests" => packages
                .Where(name => IsStore(name)
                    || name.StartsWith("Testcontainers", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Microsoft.AspNetCore.Mvc.Testing", StringComparison.OrdinalIgnoreCase))
                .Concat(projects.Where(name => name is "Soarscore.Infrastructure" or "Soarscore.Api")),
            _ => packages.Where(IsStore),
        };

        return wrong.Select(name => $"{project} may not reference {name}");
    }

    private static bool IsStore(string package) =>
        Stores.Any(store => package.Contains(store, StringComparison.OrdinalIgnoreCase));
}

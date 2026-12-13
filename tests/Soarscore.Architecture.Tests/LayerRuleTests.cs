using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using Soarscore.Application;
using Soarscore.Domain.People;
using Soarscore.Infrastructure;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

// A namespace segment named "Architecture" would shadow ArchUnitNET.Domain.Architecture,
// so the C# namespace differs from the project name.
namespace Soarscore.ArchitectureTests;

// Guards the outbound dependencies of Domain, Application and Infrastructure. The Api rule
// matches on assembly-name pattern, so Api need not be loaded; RouteShapeTests exercises Api.
public sealed class LayerRuleTests
{
    private static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(typeof(Person).Assembly, typeof(SoarscoreEventJson).Assembly, typeof(MartenEventStore).Assembly)
        .Build();

    [Fact]
    public void Domain_depends_on_nothing_outside_the_BCL()
    {
        IArchRule rule = Types().That().ResideInAssembly(typeof(Person).Assembly)
            .Should().NotDependOnAny(Types(includeReferenced: true).That()
                .ResideInAssemblyMatching(@"^(Soarscore\.Application|Soarscore\.Infrastructure|Soarscore\.Api|Marten|Npgsql|Fisher|Microsoft\.Data\.Sqlite|JasperFx)(\.|,)"))
            .Because("AGENTS.md's core architectural law and LADR-0001 §4 require the Domain layer to have zero dependencies outside the BCL.");

        rule.Check(Architecture);
    }

    [Fact]
    public void Application_depends_on_Domain_only()
    {
        IArchRule rule = Types().That().ResideInAssembly(typeof(SoarscoreEventJson).Assembly)
            .Should().NotDependOnAny(Types(includeReferenced: true).That()
                .ResideInAssemblyMatching(@"^(Soarscore\.Infrastructure|Soarscore\.Api|Marten|Npgsql|Fisher|Microsoft\.Data\.Sqlite|JasperFx)(\.|,)"))
            .Because("LADR-0001 §4.2: hexagonal dependencies point inward — Application defines ports, Infrastructure implements them, and IDocumentSession must never appear in Application. JasperFx is excluded alongside Marten deliberately (jasperfx-shared-store-contracts.md): the store contracts being store-agnostic makes them tempting to reach for in Application, and §4.2's reason for refusing is hexagonal dependency direction, which portability does not soften. Fisher and Microsoft.Data.Sqlite join the list with the second backend (multi-backend-deployment.md WI-8) — the rule names every store Infrastructure may reference, so that adding a third is a deliberate edit here rather than a silent widening.");

        rule.Check(Architecture);
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_Api()
    {
        IArchRule rule = Types().That().ResideInAssembly(typeof(MartenEventStore).Assembly)
            .Should().NotDependOnAny(Types(includeReferenced: true).That()
                .ResideInAssemblyMatching(@"^Soarscore\.Api(\.|,)"))
            .Because("Api is the outermost adapter (composition root); nothing beneath it may depend back on it.");

        rule.Check(Architecture);
    }
}

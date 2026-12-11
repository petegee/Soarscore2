using System.Reflection;
using AwesomeAssertions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Domain state is immutable: nothing visible outside the assembly can be reassigned after construction.</summary>
public sealed class DomainImmutabilityTests
{
    [Fact]
    public void No_public_domain_type_can_be_changed_after_construction()
    {
        var types = typeof(Person).Assembly.GetExportedTypes();
        types.Should().NotBeEmpty();

        RepoScan.Report(types.SelectMany(Mutable)).Should().BeEmpty();
    }

    [Fact]
    public void The_check_sees_setters_and_writable_fields()
    {
        Mutable(typeof(System.Text.StringBuilder)).Should().NotBeEmpty("it has public setters");
        Mutable(typeof(ValueTuple<int>)).Should().ContainSingle("its field is writable");
    }

    [Fact]
    public void The_check_allows_init_accessors_and_read_only_types()
    {
        Mutable(typeof(Version)).Should().BeEmpty();
        Mutable(typeof(Person)).Should().BeEmpty("init accessors are not setters");
    }

    private static IEnumerable<string> Mutable(Type type)
    {
        const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;

        var setters = type.GetProperties(Declared)
            .Where(property => property.SetMethod is { IsPublic: true } set
                && !set.ReturnParameter.GetRequiredCustomModifiers().Any(modifier => modifier.Name == "IsExternalInit"))
            .Select(property => $"{type.FullName}.{property.Name} has a setter");

        // An enum's backing field is reported as writable but cannot be assigned from C#.
        var fields = type.IsEnum
            ? []
            : type.GetFields(Declared)
                .Where(field => !field.IsInitOnly && !field.IsLiteral)
                .Select(field => $"{type.FullName}.{field.Name} is writable");

        return setters.Concat(fields);
    }
}

using System.Collections.Immutable;
using System.Reflection;
using AwesomeAssertions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Domain state exposes no collection a caller could change.</summary>
public sealed class DomainCollectionTests
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;

    private static readonly HashSet<string> SafeNamespaces =
        ["System.Collections.Immutable", "System.Collections.Frozen"];

    [Fact]
    public void No_public_domain_member_is_or_holds_a_mutable_collection()
    {
        var types = typeof(Person).Assembly.GetExportedTypes();
        types.Should().NotBeEmpty();

        RepoScan.Report(types.SelectMany(Exposed)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(List<int>))]
    [InlineData(typeof(Dictionary<string, int>))]
    [InlineData(typeof(HashSet<int>))]
    [InlineData(typeof(int[]))]
    [InlineData(typeof(IList<int>))]
    [InlineData(typeof(IDictionary<string, int>))]
    [InlineData(typeof(ISet<int>))]
    [InlineData(typeof(System.Collections.ObjectModel.Collection<int>))]
    [InlineData(typeof(IReadOnlyList<List<int>>))]
    [InlineData(typeof(ImmutableArray<int[]>))]
    public void Catches(Type type) => IsMutable(type).Should().BeTrue();

    [Theory]
    [InlineData(typeof(IReadOnlyList<int>))]
    [InlineData(typeof(IReadOnlyDictionary<string, int>))]
    [InlineData(typeof(IEnumerable<int>))]
    [InlineData(typeof(ImmutableArray<int>))]
    [InlineData(typeof(ImmutableDictionary<string, ImmutableList<int>>))]
    [InlineData(typeof(System.Collections.Frozen.FrozenSet<int>))]
    [InlineData(typeof(string))]
    public void Ignores(Type type) => IsMutable(type).Should().BeFalse();

    [Fact]
    public void Reports_a_type_whose_member_is_mutable() =>
        Exposed(typeof(System.Diagnostics.ProcessStartInfo)).Should().Contain(hit => hit.Contains(".ArgumentList ", StringComparison.Ordinal));

    [Fact]
    public void Reports_nothing_for_a_type_with_no_mutable_member() =>
        Exposed(typeof(Person)).Should().BeEmpty();

    private static IEnumerable<string> Exposed(Type type)
    {
        var properties = type.GetProperties(Declared).Select(property => (property.Name, Type: property.PropertyType));
        var fields = type.IsEnum ? [] : type.GetFields(Declared).Select(field => (field.Name, Type: field.FieldType));

        return properties.Concat(fields)
            .Where(member => IsMutable(member.Type))
            .Select(member => $"{type.FullName}.{member.Name} is {member.Type}");
    }

    private static bool IsMutable(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (type.IsArray)
        {
            return true;
        }

        if (type.IsGenericType && type.GetGenericArguments().Any(IsMutable))
        {
            return true;
        }

        return !SafeNamespaces.Contains(type.Namespace ?? string.Empty) && type.GetInterfaces().Append(type)
            .Any(candidate => IsMutableInterface(candidate));
    }

    private static bool IsMutableInterface(Type candidate)
    {
        var definition = candidate.IsGenericType ? candidate.GetGenericTypeDefinition() : candidate;
        return definition == typeof(System.Collections.ICollection)
            || definition == typeof(ICollection<>)
            || definition == typeof(IDictionary<,>)
            || definition == typeof(ISet<>);
    }
}

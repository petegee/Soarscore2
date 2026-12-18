using System.Reflection;
using AwesomeAssertions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>An id is a readonly struct around one Guid, exposed as Value.</summary>
public sealed class IdShapeTests
{
    [Fact]
    public void Every_domain_id_is_a_readonly_struct_around_one_guid()
    {
        var ids = typeof(Person).Assembly.GetExportedTypes().Where(type => type.Name.EndsWith("Id", StringComparison.Ordinal)).ToList();
        ids.Should().NotBeEmpty("a scan that sees no ids proves nothing");

        RepoScan.Report(ids.SelectMany(Defects)).Should().BeEmpty();
    }

    [Fact]
    public void Catches_each_wrong_shape()
    {
        Defects(typeof(IdShapePlantClassId)).Should().NotBeEmpty();
        Defects(typeof(IdShapePlantMutableId)).Should().NotBeEmpty();
        Defects(typeof(IdShapePlantTwoFieldsId)).Should().NotBeEmpty();
        Defects(typeof(IdShapePlantStringId)).Should().NotBeEmpty();
        Defects(typeof(IdShapePlantNoValueId)).Should().NotBeEmpty();
    }

    [Fact]
    public void Ignores_a_well_formed_id() => Defects(typeof(IdShapePlantGoodId)).Should().BeEmpty();

    private static IEnumerable<string> Defects(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (!type.IsValueType)
        {
            return [$"{type.FullName} is not a struct"];
        }

        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var value = type.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public);

        return new[]
        {
            (!type.IsDefined(typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute), inherit: false), "is not readonly"),
            (fields.Length != 1 || fields[0].FieldType != typeof(Guid), "does not hold exactly one Guid field"),
            (value?.PropertyType != typeof(Guid), "does not expose it as a Guid called Value"),
        }
        .Where(check => check.Item1)
        .Select(check => $"{type.FullName} {check.Item2}");
    }
}

public sealed record IdShapePlantClassId(Guid Value);

public record struct IdShapePlantMutableId(Guid Value);

public readonly record struct IdShapePlantTwoFieldsId(Guid Value, int Extra);

public readonly record struct IdShapePlantStringId(string Value);

public readonly record struct IdShapePlantNoValueId(Guid Key);

public readonly record struct IdShapePlantGoodId(Guid Value);

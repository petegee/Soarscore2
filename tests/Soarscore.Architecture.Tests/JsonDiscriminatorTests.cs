using System.Reflection;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using Soarscore.Api;
using Soarscore.Application;
using Soarscore.Domain;
using Soarscore.Infrastructure;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Every polymorphic type names its type discriminator the same way.</summary>
public sealed class JsonDiscriminatorTests
{
    private const string Key = "$kind";

    private static readonly Assembly[] Assemblies =
    [
        typeof(IDomainEvent).Assembly,
        typeof(SoarscoreEventJson).Assembly,
        typeof(SoarscoreStore).Assembly,
        typeof(Composition).Assembly,
    ];

    [Fact]
    public void Every_polymorphic_type_uses_the_same_discriminator_key()
    {
        var types = Assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsDefined(typeof(JsonPolymorphicAttribute)))
            .ToList();
        types.Should().NotBeEmpty("a scan that sees no polymorphic types proves nothing");

        RepoScan.Report(types.Where(Mismatched).Select(type => $"{type.FullName} uses {Describe(type)}")).Should().BeEmpty();
    }

    [Fact]
    public void Catches_a_missing_and_a_different_key()
    {
        Mismatched(typeof(JsonDiscriminatorPlantDefault)).Should().BeTrue("the default key is $type");
        Mismatched(typeof(JsonDiscriminatorPlantOther)).Should().BeTrue();
    }

    [Fact]
    public void Ignores_the_agreed_key() => Mismatched(typeof(JsonDiscriminatorPlantAgreed)).Should().BeFalse();

    private static bool Mismatched(Type type) => Describe(type) != Key;

    private static string Describe(Type type) =>
        type.GetCustomAttribute<JsonPolymorphicAttribute>()?.TypeDiscriminatorPropertyName ?? "$type";
}

[JsonPolymorphic]
public abstract record JsonDiscriminatorPlantDefault;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
public abstract record JsonDiscriminatorPlantOther;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
public abstract record JsonDiscriminatorPlantAgreed;

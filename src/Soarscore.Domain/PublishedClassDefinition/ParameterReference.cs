// A ParameterRef may stand in only for the slots typed NumberOrParam or FlagOrParam, which
// makes a reference anywhere else unrepresentable rather than checked.

using System.Diagnostics.CodeAnalysis;

namespace Soarscore.Domain.PublishedClassDefinition;

// Neither union may carry [JsonPolymorphic]: System.Text.Json throws when it meets a converter.
/// <summary>A number, or a reference to a declared <see cref="Parameter"/>.</summary>
[SuppressMessage("Design", "CA1034:Nested types should not be visible",
    Justification = "Deliberate discriminated-union shape (LADR-0003, ADR-0002): the nested Literal/Ref records have private protected constructors, so the union base is the sole point of instantiation; un-nesting would collide Literal/Ref across the two unions.")]
public abstract record NumberOrParam
{
    private protected NumberOrParam() { }

    public sealed record Literal(decimal Value) : NumberOrParam;

    public sealed record Ref(string ParameterName) : NumberOrParam;

    public static implicit operator NumberOrParam(decimal v) => new Literal(v);

    public static implicit operator NumberOrParam(int v) => new Literal(v);

    /// <summary>A reference to the named Parameter.</summary>
    public static NumberOrParam Param(string name) => new Ref(name);

    public static NumberOrParam FromDecimal(decimal v) => new Literal(v);

    public static NumberOrParam FromInt32(int v) => new Literal(v);
}

/// <summary>A flag, or a reference to a declared <see cref="Parameter"/>.</summary>
[SuppressMessage("Design", "CA1034:Nested types should not be visible",
    Justification = "Deliberate discriminated-union shape (LADR-0003, ADR-0002): the nested Literal/Ref records have private protected constructors, so the union base is the sole point of instantiation; un-nesting would collide Literal/Ref across the two unions.")]
public abstract record FlagOrParam
{
    private protected FlagOrParam() { }

    public sealed record Literal(bool Value) : FlagOrParam;

    public sealed record Ref(string ParameterName) : FlagOrParam;

    public static implicit operator FlagOrParam(bool v) => new Literal(v);

    /// <summary>A reference to the named Parameter.</summary>
    public static FlagOrParam Param(string name) => new Ref(name);

    public static FlagOrParam FromBoolean(bool v) => new Literal(v);
}

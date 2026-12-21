using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Every parameter slot a task can hold is found by <see cref="ParameterResolver.TaskReferencesParameter"/>,
/// the fallbacks apply only to a null slot, and an exception built without a parameter names none.</summary>
public class ParameterResolverSlotTests
{
    private const string Name = "p";

    private static readonly ImmutableDictionary<string, MeasuredValue> NoBindings = ImmutableDictionary<string, MeasuredValue>.Empty;

    private static readonly TaskDefinition Bare = new()
    {
        Code = "t",
        Name = "t",
        Metrics = [],
        Flights = new AllFlights(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed },
        Score = [],
    };

    private static NumberOrParam Ref => NumberOrParam.Param(Name);

    private static ReflightRule ReflightWith(NumberOrParam? minNewGroupSize) => new()
    {
        EntitledScores = ReflightSelection.Replacement,
        OthersScore = ReflightSelection.Replacement,
        MinNewGroupSize = minNewGroupSize,
    };

    private static PiecewiseTerm PiecewiseWith(NumberOrParam? origin, NumberOrParam? from, NumberOrParam? to) => new()
    {
        MetricRef = "m",
        Origin = origin,
        Bands = [new Band(from, to, 1m)],
    };

    private static ConditionalTerm ConditionalWith(ScoreTerm then, ScoreTerm? otherwise) => new()
    {
        When = new IsRecorded { MetricRef = "m" },
        Then = then,
        Else = otherwise,
    };

    private static readonly ScoreTerm Plain = new ConstantTerm { Value = 1m };

    private static readonly ScoreTerm RefInCap = new RateTerm { MetricRef = "m", Rate = 1m, Cap = Ref };

    private static readonly Dictionary<string, TaskDefinition> TasksBySlot = new()
    {
        ["working time"] = Bare with { Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = Ref } },
        ["preparation time"] = Bare with { Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, PreparationTime = Ref } },
        ["max launches"] = Bare with { Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, MaxLaunches = Ref } },
        ["group minimum"] = Bare with { Group = new GroupConstraint { MinPerGroup = Ref } },
        ["reflight minimum new group"] = Bare with { Reflight = ReflightWith(Ref) },
        ["score rate cap"] = Bare with { Score = [RefInCap] },
        ["score normalised rate cap"] = Bare with { ScoreNormalised = [RefInCap] },
        ["piecewise origin"] = Bare with { Score = [PiecewiseWith(Ref, 1m, 2m)] },
        ["piecewise band from"] = Bare with { Score = [PiecewiseWith(1m, Ref, 2m)] },
        ["piecewise band to"] = Bare with { Score = [PiecewiseWith(1m, 1m, Ref)] },
        ["conditional then"] = Bare with { Score = [ConditionalWith(RefInCap, Plain)] },
        ["conditional else"] = Bare with { Score = [ConditionalWith(Plain, RefInCap)] },
        ["conditional without else"] = Bare with { Score = [ConditionalWith(RefInCap, null)] },
    };

    public static TheoryData<string> Slots() => [.. TasksBySlot.Keys];

    [Theory]
    [MemberData(nameof(Slots))]
    public void A_task_naming_the_parameter_in_any_slot_references_it(string slot)
    {
        var task = TasksBySlot[slot];

        ParameterResolver.TaskReferencesParameter(task, Name).Should().BeTrue($"the {slot} names it");
        ParameterResolver.TaskReferencesParameter(task, "other").Should().BeFalse($"the {slot} names only {Name}");
    }

    [Fact]
    public void A_task_with_no_parameter_slots_references_nothing()
    {
        var literalOnly = Bare with
        {
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600m, PreparationTime = 0m, MaxLaunches = 2 },
            Group = new GroupConstraint { MinPerGroup = 3m },
            Reflight = ReflightWith(null),
            Score = [PiecewiseWith(1m, 1m, 2m), ConditionalWith(Plain, null)],
        };

        ParameterResolver.TaskReferencesParameter(literalOnly, Name).Should().BeFalse();
    }

    [Fact]
    public void A_piecewise_band_naming_the_parameter_at_only_one_end_still_references_it()
    {
        var from = Bare with { Score = [PiecewiseWith(null, Ref, 2m)] };
        var to = Bare with { Score = [PiecewiseWith(null, 1m, Ref)] };

        ParameterResolver.TaskReferencesParameter(from, Name).Should().BeTrue();
        ParameterResolver.TaskReferencesParameter(to, Name).Should().BeTrue();
    }

    [Fact]
    public void ResolveOr_resolves_a_present_slot_and_falls_back_only_for_a_null_one()
    {
        var bindings = new Dictionary<string, MeasuredValue> { [Name] = MeasuredValue.Of(7m) };

        ParameterResolver.ResolveOr(Ref, bindings, [], 99m).Should().Be(7m);
        ParameterResolver.ResolveOr(5m, NoBindings, [], 99m).Should().Be(5m);
        ParameterResolver.ResolveOr(null, NoBindings, [], 99m).Should().Be(99m);
    }

    [Fact]
    public void ResolveFlagOr_resolves_a_present_slot_and_falls_back_only_for_a_null_one()
    {
        var bindings = new Dictionary<string, MeasuredValue> { [Name] = MeasuredValue.Of(true) };

        ParameterResolver.ResolveFlagOr(FlagOrParam.Param(Name), bindings, [], false).Should().BeTrue();
        ParameterResolver.ResolveFlagOr(false, NoBindings, [], true).Should().BeFalse();
        ParameterResolver.ResolveFlagOr(null, NoBindings, [], true).Should().BeTrue();
        ParameterResolver.ResolveFlagOr(null, NoBindings, [], false).Should().BeFalse();
    }

    [Fact]
    public void An_unbound_parameter_with_an_uninitialised_declaration_list_is_unresolved_not_a_crash()
    {
        FluentActions.Invoking(() => ParameterResolver.Resolve(Ref, NoBindings, default))
            .Should().Throw<UnresolvedParameterException>().Which.ParameterName.Should().Be(Name);
    }

    [Fact]
    public void An_exception_built_without_a_parameter_names_none()
    {
        new UnresolvedParameterException().ParameterName.Should().BeEmpty();
        new UnresolvedParameterException("boom", new InvalidOperationException()).ParameterName.Should().BeEmpty();
    }
}

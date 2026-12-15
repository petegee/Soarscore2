// One random breakage per adoption check 17-28; each generated definition must raise only that check's defect.

using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

internal static class ClassDefinitionMutations17To28
{
    private const string Prefix = "class-definition.";

    public static IReadOnlyList<Gen<(ClassDefinition Definition, string ExpectedCode)>> Each =>
    [
        QualifyingSourceNotEarlier, UndefinedMixed, BestDroppedWithoutDrops, EmptyPermittedScopes, EqualPlacesMixed,
        WhenNotRecordedKindMismatch, IsRecordedOutsideFlightGate, AssumptionOnIsRecordedMetric,
        SingleFlightWithoutLimit, SingleFlightLimitNotOne, LastFlightLimitOne, NonPositiveMaxDeduction,
        NonPositiveStartTarget, NonPositiveStep, NonPositiveCount, LadderWithoutMetricTerm,
        UndroppableUndeclared, UndroppableNotZeroFlight,
    ];

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> QualifyingSourceNotEarlier { get; } =
        Gen.Int[-3, 1].Select(source => WithTieBreaks([new QualifyingPosition { SourcePhaseOrdinal = source }],
            "check-17.qualifying-position-source-not-earlier"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> UndefinedMixed { get; } =
        from stated in Gen.Int[1, 3]
        from first in Gen.Bool
        select WithTieBreaks(Mixed(new UndefinedRequiresRuling(), stated, first), "check-18.undefined-requires-ruling-mixed-with-stated");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> BestDroppedWithoutDrops { get; } =
        Gen.Int[0, 2].Select(before => WithTieBreaks(
            [.. Enumerable.Repeat<TieBreakDirective>(new AdditionalFullRound(), before), new BestDroppedScore()],
            "check-19.best-dropped-score-without-drop-policy"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> EmptyPermittedScopes { get; } =
        from effect in Gen.Enum<PenaltyEffect>()
        from n in Gen.Int[1, 999_999]
        select (Minimal() with { Penalties = [Penalty($"p{n}", effect) with { PermittedScopes = [] }] },
            Prefix + "check-20.permitted-scopes-empty");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> EqualPlacesMixed { get; } =
        from stated in Gen.Int[1, 3]
        from first in Gen.Bool
        select WithTieBreaks(Mixed(new EqualPlaces(), stated, first), "check-21.equal-places-mixed-with-stated");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> WhenNotRecordedKindMismatch { get; } =
        from flagMetric in Gen.Bool
        from number in Gen.Int[-100, 100]
        from flag in Gen.Bool
        select (WithTask(t => t with
        {
            Metrics = [.. t.Metrics, flagMetric
                ? new MetricDefinition { Name = "extra", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(number) }
                : new MetricDefinition { Name = "extra", Kind = MeasuredKind.Number, Unit = "s", WhenNotRecorded = MeasuredValue.Of(flag) }],
        }), Prefix + "check-22.when-not-recorded-kind-mismatch");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> IsRecordedOutsideFlightGate { get; } =
        from extra in Gen.Int[0, 3]
        from pick in Gen.Int[0, extra]
        select (WithTask(t => t with
        {
            Metrics = [.. t.Metrics, .. Enumerable.Range(0, extra).Select(i => new MetricDefinition { Name = $"m{i}", Kind = MeasuredKind.Number, Unit = "s" })],
            ValidWhen = new IsRecorded { MetricRef = pick == extra ? "flightTime" : $"m{pick}" },
        }), Prefix + "check-23.is-recorded-outside-flight-gate");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> AssumptionOnIsRecordedMetric { get; } =
        from flagMetric in Gen.Bool
        from number in Gen.Int[-100, 100]
        from flag in Gen.Bool
        select (WithTask(t => t with
        {
            Metrics = [.. t.Metrics, flagMetric
                ? new MetricDefinition { Name = "extra", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(flag) }
                : new MetricDefinition { Name = "extra", Kind = MeasuredKind.Number, Unit = "s", WhenNotRecorded = MeasuredValue.Of(number) }],
            FlightValidWhen = new IsRecorded { MetricRef = "extra" },
        }), Prefix + "check-24.assumption-on-is-recorded-metric");

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> SingleFlightWithoutLimit { get; } =
        Gen.Int[1, 9999].Select(working => (WithTask(t => t with
        {
            Flights = new SingleFlight(),
            Timing = t.Timing with { WorkingTime = working, MaxLaunches = null },
        }), Prefix + "check-25.single-flight-without-max-launches"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> SingleFlightLimitNotOne { get; } =
        Gen.Int[2, 50].Select(limit => (WithTask(t => t with
        {
            Flights = new SingleFlight(),
            Timing = t.Timing with { MaxLaunches = limit },
        }), Prefix + "check-25.single-flight-max-launches-not-one"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> LastFlightLimitOne { get; } =
        Gen.Int[1, 9999].Select(working => (WithTask(t => t with
        {
            Timing = t.Timing with { WorkingTime = working, MaxLaunches = 1 },
        }), Prefix + "check-25.last-flight-with-max-launches-one"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> NonPositiveMaxDeduction { get; } =
        Gen.Int[-1000, 0].Select(cap => (Minimal() with
        {
            Penalties = [Penalty("p", PenaltyEffect.DeductPoints) with { MaxDeduction = cap }],
        }, Prefix + "check-26.max-deduction-not-positive"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> NonPositiveStartTarget { get; } =
        Gen.Int[-100, 0].Select(start => Ladder(start, 15, 7, "check-27.ladder-start-target-not-positive"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> NonPositiveStep { get; } =
        Gen.Int[-100, 0].Select(step => Ladder(30, step, 7, "check-27.ladder-step-not-positive"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> NonPositiveCount { get; } =
        Gen.Int[-20, 0].Select(count => Ladder(30, 15, count, "check-27.ladder-count-not-positive"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> LadderWithoutMetricTerm { get; } =
        Gen.Int[0, 500].Select(value => (WithTask(t => t with
        {
            Flights = new LadderFlights { StartTarget = 30, Step = 15, Count = 7 },
            Score = [new ConstantTerm { Value = value }],
        }), Prefix + "check-27.ladder-without-metric-score-term"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> UndroppableUndeclared { get; } =
        Gen.Int[1, 999_999].Select(n => (WithUndroppable([$"missing{n}"], Penalty("declared", PenaltyEffect.ZeroFlight)),
            Prefix + "check-28.undroppable-infraction-undeclared"));

    private static Gen<(ClassDefinition Definition, string ExpectedCode)> UndroppableNotZeroFlight { get; } =
        from others in Gen.Enum<PenaltyEffect>().Where(e => e != PenaltyEffect.ZeroFlight).Array[1, 3]
        select (WithUndroppable(["listed"], Penalty("listed", [.. others.Distinct()])),
            Prefix + "check-28.undroppable-infraction-not-zero-flight");

    private static IEnumerable<TieBreakDirective> Mixed(TieBreakDirective alone, int stated, bool first)
    {
        var others = Enumerable.Repeat<TieBreakDirective>(new TieBreakFlyoff(), stated);
        return first ? others.Prepend(alone) : others.Append(alone);
    }

    private static (ClassDefinition, string) WithTieBreaks(IEnumerable<TieBreakDirective> rungs, string check)
    {
        var definition = Minimal();
        return (definition with { Phases = [definition.Phases[0] with { TieBreaks = [.. rungs] }] }, Prefix + check);
    }

    private static (ClassDefinition, string) Ladder(int start, int step, int count, string check) =>
        (WithTask(t => t with { Flights = new LadderFlights { StartTarget = start, Step = step, Count = count } }), Prefix + check);

    private static ClassDefinition WithTask(Func<TaskDefinition, TaskDefinition> change)
    {
        var definition = Minimal();
        return WithSingleTask(definition, change(definition.Phases[0].Tasks[0]));
    }

    private static ClassDefinition WithUndroppable(string[] listed, PenaltyDefinition penalty)
    {
        var definition = Minimal();
        var drop = new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, UndroppableInfractions = [.. listed] };
        return definition with { Penalties = [penalty], Phases = [definition.Phases[0] with { Drops = [drop] }] };
    }

    private static PenaltyDefinition Penalty(string code, params PenaltyEffect[] effects) => new()
    {
        InfractionType = code,
        Effects = [.. effects.Select(e => new PenaltyEffectSpec(e, e == PenaltyEffect.DeductPoints ? 100m : null))],
    };
}

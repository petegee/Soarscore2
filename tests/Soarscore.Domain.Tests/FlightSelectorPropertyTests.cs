using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>FlightSelector properties, including the rounding invariant: the rounding
/// block is duplicated across the two engines, so each is tested on its own surface.</summary>
public class FlightSelectorPropertyTests
{
    private static readonly Gen<decimal> Score =
        Gen.Int[1, 100_000].Select(i => i / 100m);

    private static readonly Gen<RoundingMode> Mode =
        Gen.OneOf(RoundingMode.Truncate, RoundingMode.HalfUp, RoundingMode.Ceiling);

    private static readonly Gen<decimal> Precision = Gen.OneOf(1m, 0.1m, 0.01m, 0.001m);

    private static readonly Gen<Rounding> RoundingGen =
        from mode in Mode
        from precision in Precision
        select new Rounding(mode, precision);

    [Fact]
    public void Rounded_raw_score_is_exact_multiple_of_precision()
    {
        (from score in Score
         from rounding in RoundingGen
         select (score, rounding))
        .Sample(t =>
        {
            var task = MakeTask(t.rounding);
            var flight = new InterpretedFlight(
                new FlightResult(FlightResultState.Valid, new ResolvedMeasurements(new Dictionary<string, MeasuredValue>())),
                t.score,
                new Dictionary<int, TermContribution>());

            var result = FlightSelector.SelectAndScore(
                entry: null,
                task: task,
                interpretedFlights: [flight]);

            return result.State == TaskResultState.Valid
                && result.RawScore % t.rounding.Precision == 0m;
        });
    }

    // -------------------------------------------------

    [Fact]
    public void ExactlyNInOrder_selects_the_first_N_flights_in_capture_order()
    {
        // F3K.11.11 and F3K.11.13: "Exactly N flights ... in order" means the first N flown,
        // never the last N. No fixture records more than N, so only this reaches it.
        (from flightCount in Gen.Int[4, 12]
         select flightCount)
        .Sample(flightCount =>
        {
            var task = MakeExactlyNTask(3, []);
            var flights = CreateFlights([.. Enumerable.Range(1, flightCount).Select(i => 100m + i)]);
            var result = FlightSelector.SelectAndScore(null, task, flights);

            result.State.Should().Be(TaskResultState.Valid);
            var sequences = result.Selection!.Flights
                .Select(f => (int)f.Metrics["flight.sequence"].Number!.Value)
                .ToArray();
            sequences.Should().Equal(1, 2, 3);
        });
    }

    [Fact]
    public void ExactlyNInOrder_target_assignment_follows_capture_order()
    {
        // F3K "targets in order": flight n gets target n and scores min(time, target);
        // a reversed pairing would hand flight 1 the largest target.
        (from times in ScoreValue.Array[3]
         from targets in ScoreValue.Array[3]
         select (times, targets))
        .Sample(t =>
        {
            var task = MakeExactlyNTask(3, [.. t.targets]);
            var flights = CreateFlights(t.times);
            var result = FlightSelector.SelectAndScore(null, task, flights);

            result.State.Should().Be(TaskResultState.Valid);
            var scores = result.Selection!.Flights.Select(f => f.Score).ToArray();
            foreach (var i in Enumerable.Range(0, 3))
            {
                scores[i].Should().Be(Math.Min(t.times[i], t.targets[i]),
                    $"flight {i + 1} must score min(time {t.times[i]}, target {t.targets[i]}) — capture-order pairing");
            }
        });
    }

    // ------------------------------------------------------------- helpers

    private static readonly Gen<decimal> ScoreValue =
        Gen.Int[0, 10_000].Select(i => i / 10m);

    private static ResolvedTask MakeTask(Rounding rounding) => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: null,
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: rounding,
        Reflight: null,
        Score: [],
        ScoreNormalised: []
    );

    private static ResolvedTask MakeExactlyNTask(int count, ImmutableArray<decimal> targets) => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new ExactlyNInOrder { Count = count, TargetValues = targets },
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: null,
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = null, CapScope = CapScope.PerFlight }],
        ScoreNormalised: []
    );

    private static ImmutableArray<InterpretedFlight> CreateFlights(decimal[] flightTimes)
    {
        return [.. flightTimes.Select((t, i) => new InterpretedFlight(
            new FlightResult(
                FlightResultState.Valid,
                new ResolvedMeasurements(new Dictionary<string, MeasuredValue>
                {
                    ["flightTime"] = MeasuredValue.Of(t),
                    ["flight.sequence"] = MeasuredValue.Of(i + 1),
                })),
            t,
            new Dictionary<int, TermContribution>()))];
    }
}

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Property-based tests for FlightSelector (LADR-0003: CsCheck, for
/// scoring-engine invariants). Covers the same rounding invariant as
/// NormalisationEnginePropertyTests, through this engine's own entry point
/// — the rounding block is duplicated between the two engines, so each is
/// tested through its own public surface rather than a shared helper.
/// </summary>
public class FlightSelectorPropertyTests
{
    private static readonly Gen<decimal> Score =
        Gen.Int[1, 100_000].Select(i => i / 100m);

    private static readonly Gen<RoundingMode> Mode =
        Gen.OneOfConst(RoundingMode.Truncate, RoundingMode.HalfUp, RoundingMode.Ceiling);

    private static readonly Gen<decimal> Precision = Gen.OneOfConst(1m, 0.1m, 0.01m, 0.001m);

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

    // ------------------------------------------------- WI-4 (rem_scoring WI-4)

    [Fact]
    public void ExactlyNInOrder_selects_the_first_N_flights_in_capture_order()
    {
        // F3K.11.11/K and F3K.11.13/M: "Exactly N flights … in order" — the
        // first N flown, never the last N. A last-N mutant
        // (Skip(flights.Length - take).Take(take)) takes the flights the
        // competition flew later, flipping which attempts count; no fixture
        // records more than N flights, so the invariant is only reachable here.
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
        // F3K's "targets inOrder" notation: flight 1 gets target[0], flight 2
        // target[1], flight 3 target[2]. Each flight scores min(time, target)
        // — clamped down where the flight overflew, unchanged where it
        // underflew. A reversed pairing would hand flight 1 the largest target.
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

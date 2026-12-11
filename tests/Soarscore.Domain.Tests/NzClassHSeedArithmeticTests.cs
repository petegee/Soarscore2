using System.Globalization;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>NZ Class H arithmetic from NZ.5.5: 1 pt/s to target (e)(i), −1/s over ((e)(ii), read
/// per NZ.7.5(d)), forfeit beyond 60 s over (e)(iii), landing 50 within 15 m (f)(i).</summary>
public class NzClassHSeedArithmeticTests
{
    // ------------------------------------------------------ per-task maxima
    /// <summary>Per-task max = target + 50 (230 to 470) and contest max 1750: more means
    /// normalisation, a discard or a bonus on a forfeited flight.</summary>
    [Theory]
    [InlineData(3, 230)]
    [InlineData(4, 290)]
    [InlineData(5, 350)]
    [InlineData(6, 410)]
    [InlineData(7, 470)]
    public void ClassH_per_task_maximum_is_target_plus_landing(int minutes, decimal expected)
    {
        var task = ResolveClassHTask(minutes);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(minutes * 60, landing: 1));

        result.Score.Should().Be(expected);
    }

    // ------------------------------------------------------ the flight score

    [Fact]
    public void ClassH_under_target_scores_one_point_per_second()
    {
        // NZ.5.5(e)(i): a 150 s flight against the 3-minute target scores 150
        // — partial credit, no clamping (contrast F3K.11.8's target clamp).
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(150, landing: 20));

        result.Score.Should().Be(150m);
    }

    [Fact]
    public void ClassH_overtime_is_deducted_one_point_per_second()
    {
        // NZ.5.5(e)(ii): 200 s against the 3-minute target = 180×1 + 20×(−1)
        // = 160 — the Class N worked example's reading (400 s → 320).
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(200, landing: 20));

        result.Score.Should().Be(160m);
    }

    [Fact]
    public void ClassH_exactly_sixty_seconds_over_still_scores()
    {
        // NZ.5.5(e)(iii) "MORE than 60 secs": at exactly 60 s over the flight still
        // scores target − 60 = 120. The floor is a forfeit, not a clamp.
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(240, landing: 20));

        result.Score.Should().Be(120m);
    }

    [Fact]
    public void ClassH_beyond_sixty_seconds_over_forfeits_the_whole_flight_including_the_landing()
    {
        // NZ.5.5(e)(iii): one second past the forfeit line, flight and landing bonus are
        // both zero, even on the spot: 120 at 240 s, 0 at 241 s.
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(241, landing: 1));

        result.Score.Should().Be(0m);
    }

    // ------------------------------------------------------ the landing bonus

    [Fact]
    public void ClassH_landing_inside_the_fifteen_metre_circle_scores_fifty_and_the_flight_stands()
    {
        // NZ.5.5(f)(i): 50 points within 15 m, measured to the nose, the class's own
        // single step, not the NZ.4.12/NZ.4.13 tables.
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(100, landing: 7));

        result.Score.Should().Be(150m);
    }

    [Theory]
    [InlineData("14.9", 50)]  // Ceiling/1 m capture: 14.9 reads 15 — inside
    [InlineData("15", 50)]  // exactly on the circle
    [InlineData("15.1", 0)] // 15.1 reads 16 — outside; the bonus is zero, the flight stands
    public void ClassH_landing_boundary_follows_the_ceiling_capture_rounding(string landing, decimal landingPoints)
    {
        // No capture precision is stated: Ceiling to 1 m (the NZ.4.13 "next full metre"
        // convention) never awards a bonus to an outside reading.
        var task = ResolveClassHTask(3);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(60, decimal.Parse(landing, CultureInfo.InvariantCulture)));

        result.Score.Should().Be(60 + landingPoints);
    }

    [Fact]
    public void ClassH_landing_outside_the_circle_keeps_the_flight_points()
    {
        // NZ.5.5(f)(i): outside 15 m only the bonus is zero, unlike landedOutsideFieldBounds,
        // a recorded infraction that zeroes the whole flight.
        var task = ResolveClassHTask(5);

        var result = FlightInterpreter.Interpret(task, 1, ClassHMetrics(280, landing: 16));

        result.Score.Should().Be(280m);
    }

    // ------------------------------------------------------ helpers

    private static ResolvedTask ResolveClassHTask(int minutes)
    {
        var task = SeedNzHThermal2M.Definition.Phases[0].Tasks.Single(t => t.Code == $"{minutes}");
        return ParameterResolver.ResolveTask(task, new Dictionary<string, MeasuredValue>(), []);
    }

    private static Dictionary<string, MeasuredValue> ClassHMetrics(decimal flightTime, decimal landing) => new()
    {
        ["flightTime"] = MeasuredValue.Of(flightTime),
        ["landingDistance"] = MeasuredValue.Of(landing),
    };
}

using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Xunit;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// The F3K poker capture, driven without a store: under a class that declares
/// targetTime each achieved slot is one flight with target and time equal to the
/// slot value; under a class that does not, the plain flightTime-only capture stays.
/// </summary>
public sealed class F3KPokerCaptureTests
{
    private const string Seed = "85e-nz-f3k-gliderscore.json";

    private static ScoresRow Row(string slug, int round, long pilot) =>
        FixtureLoader.Load(slug).ScoresRaw.Rows.Single(r => r.RoundNo == round && r.PilotNo == pilot && r.ReFlightNo == 0);

    [Fact]
    public void Poker_of_five_under_a_targetTime_class_sends_target_and_time_equal_per_slot_in_order()
    {
        var fixture = FixtureLoader.Load("f3k-southern-fling");
        var row = Row("f3k-southern-fling", 4, 78);

        var captures = ReplayDriver.CaptureF3KInputs(fixture, SeedDefinitionLoader.Load(Seed), row)!;

        captures.Select(c => (c.Metric, c.Value, c.Flight)).Should().Equal(
            ("targetTime", 90m, 1), ("flightTime", 90m, 1),
            ("targetTime", 120m, 2), ("flightTime", 120m, 2),
            ("targetTime", 90m, 3), ("flightTime", 90m, 3),
            ("targetTime", 72m, 4), ("flightTime", 72m, 4));
    }

    [Fact]
    public void Poker_of_three_keeps_fractional_slot_values()
    {
        var fixture = FixtureLoader.Load("f3k-june-2020");
        var row = Row("f3k-june-2020", 7, 75);

        var captures = ReplayDriver.CaptureF3KInputs(fixture, SeedDefinitionLoader.Load(Seed), row)!;

        captures.Select(c => (c.Metric, c.Value, c.Flight)).Should().Equal(
            ("targetTime", 150m, 1), ("flightTime", 150m, 1),
            ("targetTime", 150m, 2), ("flightTime", 150m, 2),
            ("targetTime", 277.5m, 3), ("flightTime", 277.5m, 3));
    }

    [Fact]
    public void A_zero_poker_slot_produces_no_flight()
    {
        var fixture = FixtureLoader.Load("f3k-southern-fling");

        var captures = ReplayDriver.CaptureF3KInputs(fixture, SeedDefinitionLoader.Load(Seed), Row("f3k-southern-fling", 4, 85))!;

        captures.Select(c => (c.Metric, c.Value, c.Flight)).Should().Equal(
            ("targetTime", 60m, 1), ("flightTime", 60m, 1),
            ("targetTime", 60m, 2), ("flightTime", 60m, 2));
    }

    [Theory]
    [InlineData("f3k-southern-fling", 4, 78L, 4)]
    [InlineData("f3k-june-2020", 7, 75L, 3)]
    public void Poker_under_the_fixtures_own_class_captures_flightTime_only(string slug, int round, long pilot, int flights)
    {
        var fixture = FixtureLoader.Load(slug);

        var captures = ReplayDriver.CaptureF3KInputs(fixture, fixture.Definition, Row(slug, round, pilot))!;

        captures.Should().HaveCount(flights).And.OnlyContain(c => c.Metric == "flightTime");
    }

    [Fact]
    public void An_all_zero_poker_row_stays_flight_less()
    {
        var fixture = FixtureLoader.Load("f3k-southern-fling");

        ReplayDriver.CaptureF3KInputs(fixture, SeedDefinitionLoader.Load(Seed), Row("f3k-southern-fling", 4, 89))
            .Should().BeNull();
    }
}

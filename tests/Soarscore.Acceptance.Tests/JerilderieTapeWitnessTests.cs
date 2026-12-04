using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Queries.Scoring;
using Xunit;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// What the parallel-run ledger's three grains do not carry for jerilderie-2010 under 50-f3j:
/// totals, discards, the penalty, the population and the recorded tape readings.
/// </summary>
[Trait("Category", "gliderscore")]
public sealed class JerilderieTapeWitnessTests
{
    private const long PenalisedPilot = 2;

    // Recomputed from scores-raw.json under the seed's rules, independently of the engine:
    // flight points capped at 599 and no landing from 600 s (F3J.10.1 c, F3J.10.9), group scores
    // truncated to 0.1 (F3J.10.11), the lowest score discarded (F3J.3.1 a), then the 100 points
    // for a towline not cleared within 30 s (F3J.8.3 b).
    private static readonly (long Pilot, decimal Total, int DroppedRound, decimal DroppedValue, int Place)[] SeedResults =
    [
        (1, 10970.5m, 14, 434.7m, 31),
        (2, 10449.1m, 14, 54.8m, 41),
        (3, 10170.1m, 3, 0.0m, 47),
        (4, 12534.2m, 3, 789.6m, 1),
        (5, 12437.8m, 11, 772.0m, 2),
        (6, 10370.6m, 4, 413.5m, 44),
        (7, 10314.9m, 14, 527.6m, 46),
        (8, 7159.1m, 5, 0.0m, 59),
        (9, 9508.2m, 1, 417.6m, 52),
        (10, 12104.7m, 5, 727.4m, 4),
        (11, 11648.5m, 11, 671.8m, 15),
        (12, 11910.5m, 1, 668.5m, 7),
        (13, 12265.7m, 4, 622.9m, 3),
        (14, 10698.7m, 3, 527.2m, 37),
        (15, 7739.2m, 14, 0.0m, 58),
        (16, 10434.9m, 2, 572.5m, 42),
        (17, 11677.2m, 5, 857.3m, 13),
        (18, 11777.3m, 9, 555.0m, 11),
        (19, 11689.3m, 2, 615.7m, 12),
        (20, 11511.1m, 5, 697.2m, 20),
        (21, 11870.2m, 12, 773.3m, 8),
        (22, 11501.0m, 1, 718.7m, 22),
        (23, 10388.9m, 8, 545.1m, 43),
        (24, 11414.1m, 4, 715.1m, 23),
        (25, 11297.9m, 4, 512.9m, 26),
        (26, 11858.7m, 14, 743.1m, 9),
        (27, 11204.7m, 7, 530.0m, 28),
        (28, 11277.7m, 11, 591.6m, 27),
        (29, 11523.7m, 5, 505.0m, 18),
        (30, 11670.1m, 3, 706.1m, 14),
        (31, 11057.2m, 8, 384.5m, 30),
        (32, 820.6m, 14, 0.0m, 63),
        (33, 11513.4m, 11, 810.3m, 19),
        (34, 9360.2m, 6, 377.3m, 53),
        (35, 10494.1m, 11, 0.0m, 39),
        (36, 9774.3m, 2, 383.2m, 50),
        (37, 10460.2m, 8, 482.0m, 40),
        (38, 10001.2m, 3, 462.5m, 49),
        (40, 10932.9m, 12, 296.9m, 33),
        (41, 11334.3m, 1, 88.1m, 25),
        (42, 10907.8m, 8, 0.0m, 34),
        (44, 10732.9m, 1, 543.1m, 36),
        (45, 11957.1m, 7, 612.9m, 6),
        (48, 11348.0m, 6, 720.6m, 24),
        (51, 10054.3m, 7, 578.4m, 48),
        (52, 10963.4m, 14, 582.9m, 32),
        (53, 11634.9m, 8, 553.8m, 16),
        (55, 11503.5m, 14, 639.2m, 21),
        (56, 12068.1m, 5, 677.7m, 5),
        (57, 9193.8m, 4, 275.2m, 55),
        (58, 10756.2m, 3, 566.2m, 35),
        (59, 7918.4m, 7, 49.3m, 57),
        (60, 9519.1m, 1, 276.0m, 51),
        (61, 10543.4m, 3, 500.7m, 38),
        (62, 11529.2m, 7, 858.1m, 17),
        (65, 9338.3m, 9, 257.5m, 54),
        (66, 8831.1m, 4, 0.0m, 56),
        (67, 4588.4m, 14, 0.0m, 61),
        (69, 840.7m, 14, 0.0m, 62),
        (70, 10351.9m, 5, 595.4m, 45),
        (71, 11814.8m, 4, 504.3m, 10),
        (73, 6921.2m, 5, 0.0m, 60),
        (74, 11148.1m, 1, 303.4m, 29),
    ];

    private static Task<ParallelRun> RunAsync() => GliderscoreRuns.ParallelRunAsync("jerilderie-2010", "50-f3j");

    [Fact]
    public async Task Every_pilot_has_the_recomputed_total_single_discard_and_place()
    {
        var run = await RunAsync();
        var rows = await Comparator.ConservationByCompetitor(run.Outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);
        var result = await Comparator.GetAsync<CompetitionScoreView>(
            AcceptanceFixture.Client, $"/competition-result?competitionRef={run.Outcome.CompetitionId.Value}");

        var pilotByCompetitor = run.Outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var placeByPilot = result.Scores.ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Placing);
        var actual = rows.Select(r =>
        {
            var pilot = pilotByCompetitor[r.Competitor];
            var dropped = r.DroppedCells.Should().ContainSingle($"pilot {pilot} discards one score").Subject;

            return (Pilot: pilot, Total: r.FinalScore, DroppedRound: dropped.RoundNo, DroppedValue: dropped.Value,
                Place: placeByPilot[pilot]!.Value);
        });

        result.Scores.Should().HaveCount(SeedResults.Length).And.OnlyContain(s => !s.Disqualified);
        actual.Should().BeEquivalentTo(SeedResults);
        Comparator.BreaksOf(rows).Should().BeEmpty();
    }

    [Fact]
    public async Task Only_pilot_2_is_penalised_with_the_assigned_towline_infraction()
    {
        var run = await RunAsync();
        var competition = await Comparator.LoadCompetitionAsync(AcceptanceFixture.EventStore, run.Outcome);
        var entries = await Comparator.LoadEntriesAsync(AcceptanceFixture.EventStore, run.Outcome);
        var rows = await Comparator.ConservationByCompetitor(run.Outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        var penalty = competition.Penalties.Should().ContainSingle().Subject;
        penalty.InfractionType.Should().Be("towlineNotClearedWithin30s");
        penalty.Discretionary.Should().BeNull();
        penalty.CompetitorRef.Should().Be(run.Outcome.CompetitorByPilotNo[PenalisedPilot]);
        entries.Values.SelectMany(e => e.Penalties).Should().BeEmpty();
        rows.Where(r => r.PenaltyDeduction != 0m).Should().ContainSingle()
            .Which.Should().Match<Comparator.ConservationRow>(r =>
                r.Competitor == run.Outcome.CompetitorByPilotNo[PenalisedPilot] && r.PenaltyDeduction == 100m);
    }

    [Fact]
    public async Task Every_flown_landing_is_recorded_as_the_reading_on_the_declared_tape()
    {
        var run = await RunAsync();
        var entries = await Comparator.LoadEntriesAsync(AcceptanceFixture.EventStore, run.Outcome);
        var flown = run.Fixture.ScoresRaw.Rows.Where(r => r.Time1Mins > 0m).ToList();

        var recorded = flown.Select(row =>
        {
            var slot = new ReplaySlotKey(row.TaskNo, row.RoundNo, row.GroupNo, row.ReFlightNo, row.PilotNo);
            var landing = entries[run.Outcome.EntryIdBySlot[slot]].Flights
                .SelectMany(f => f.Measurements)
                .Single(m => m.Metric == "landingDistance");

            return (slot, Reading: landing.Value.Number, landing.Instrument);
        });

        flown.Should().HaveCount(843);
        recorded.Should().BeEquivalentTo(flown.Select(row => (
            slot: new ReplaySlotKey(row.TaskNo, row.RoundNo, row.GroupNo, row.ReFlightNo, row.PilotNo),
            Reading: (decimal?)row.Landing,
            Instrument: (string?)"nz-f3j-side")));
    }
}

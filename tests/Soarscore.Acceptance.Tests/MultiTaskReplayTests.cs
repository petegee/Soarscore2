using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;
using Comparator = Soarscore.Acceptance.Tests.Support.Gliderscore.Comparator;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// The replay harness's multi-task round self-tests, on an in-memory F3B-shaped
/// fixture whose every expected number is computed by hand from the class's
/// own rules: six pilots, two rounds, Duration / Distance / Speed per round,
/// a sparse group number, a Duration make-up, a zero-time Duration row, a
/// zero-leg Distance row, a zero-time Speed row and a same-round Distance
/// re-flight of the whole group.
/// </summary>
[Trait("Category", "gliderscore")]
public sealed class MultiTaskReplayTests
{
    private const string Slug = "synthetic-multi-task";
    private const int Duration = 1;
    private const int Distance = 2;
    private const int Speed = 3;

    // Task, round, group, re-flight, pilot, SeqNo, the task's input (packed
    // time, legs; unused for Speed, whose time is the oracle's stored raw),
    // landing metres, OriginalRoundNo, then the hand-computed raw and
    // normalised cells. Duration raw is seconds flown plus landing points,
    // Distance raw is the leg count, Speed raw is the time; each group
    // normalises against its best to 1000 (Speed: 1000 x best time / own).
    private sealed record Spec(
        int Task, int Round, int Group, int ReFlight, long Pilot, int Seq,
        decimal Input, decimal Landing, long OriginalRound, decimal Raw, decimal Norm);

    private static readonly Spec[] Specs =
    [
        // Duration, round 1: groups 2 and 5 (a sparse numbering). Pilot 106 flies
        // round 1's Duration as a make-up in round 2, so his slot here is
        // prescription-only.
        new(Duration, 1, 2, 0, 101, 1, 640, 1, 1, 500, 1000),
        new(Duration, 1, 2, 0, 102, 2, 500, 5, 1, 380, 760),
        new(Duration, 1, 2, 0, 103, 3, 600, 3, 1, 450, 900),
        new(Duration, 1, 5, 0, 104, 1, 500, 1, 1, 400, 1000),
        new(Duration, 1, 5, 0, 105, 2, 400, 5, 1, 320, 800),

        // Duration, round 2: group 1 hosts pilot 106's make-up for round 1;
        // pilot 102's flown zero is a valid result.
        new(Duration, 2, 1, 0, 101, 1, 500, 1, 2, 400, 1000),
        new(Duration, 2, 1, 0, 103, 2, 400, 3, 2, 330, 825),
        new(Duration, 2, 1, 0, 105, 3, 200, 5, 2, 200, 500),
        new(Duration, 2, 1, 0, 106, 4, 200, 3, 1, 210, 525),
        new(Duration, 2, 2, 0, 102, 1, 0, 0, 2, 0, 0),
        new(Duration, 2, 2, 0, 104, 2, 640, 1, 2, 500, 1000),
        new(Duration, 2, 2, 0, 106, 3, 500, 3, 2, 390, 780),

        // Distance, round 1: a two-pilot group whose zero-leg pilot is a valid result.
        new(Distance, 1, 1, 0, 101, 1, 10, 0, 1, 10, 1000),
        new(Distance, 1, 1, 0, 102, 2, 5, 0, 1, 5, 500),
        new(Distance, 1, 1, 0, 103, 3, 8, 0, 1, 8, 800),
        new(Distance, 1, 1, 0, 104, 4, 4, 0, 1, 4, 400),
        new(Distance, 1, 2, 0, 105, 1, 8, 0, 1, 8, 1000),
        new(Distance, 1, 2, 0, 106, 2, 0, 0, 1, 0, 0),

        // Distance, round 2: group 2 flies, then the whole group re-flies
        // (pilot 104 entitled; 105 and 106 fillers).
        new(Distance, 2, 1, 0, 101, 1, 5, 0, 2, 5, 500),
        new(Distance, 2, 1, 0, 102, 2, 10, 0, 2, 10, 1000),
        new(Distance, 2, 1, 0, 103, 3, 2, 0, 2, 2, 200),
        new(Distance, 2, 2, 0, 104, 1, 8, 0, 2, 8, 800),
        new(Distance, 2, 2, 0, 105, 2, 4, 0, 2, 4, 400),
        new(Distance, 2, 2, 0, 106, 3, 10, 0, 2, 10, 1000),
        new(Distance, 2, 2, 1, 104, 1, 5, 0, 2, 5, 500),
        new(Distance, 2, 2, 1, 105, 2, 10, 0, 2, 10, 1000),
        new(Distance, 2, 2, 1, 106, 3, 2, 0, 2, 2, 200),

        // Speed: one group of all six; pilot 104's round 1 time is zero.
        new(Speed, 1, 1, 0, 101, 1, 0, 0, 1, 20, 1000),
        new(Speed, 1, 1, 0, 102, 2, 0, 0, 1, 40, 500),
        new(Speed, 1, 1, 0, 103, 3, 0, 0, 1, 25, 800),
        new(Speed, 1, 1, 0, 104, 4, 0, 0, 1, 0, 0),
        new(Speed, 1, 1, 0, 105, 5, 0, 0, 1, 50, 400),
        new(Speed, 1, 1, 0, 106, 6, 0, 0, 1, 32, 625),
        new(Speed, 2, 1, 0, 101, 1, 0, 0, 2, 25, 800),
        new(Speed, 2, 1, 0, 102, 2, 0, 0, 2, 20, 1000),
        new(Speed, 2, 1, 0, 103, 3, 0, 0, 2, 50, 400),
        new(Speed, 2, 1, 0, 104, 4, 0, 0, 2, 40, 500),
        new(Speed, 2, 1, 0, 105, 5, 0, 0, 2, 100, 200),
        new(Speed, 2, 1, 0, 106, 6, 0, 0, 2, 80, 250),
    ];

    // The official totals: the entitled re-flyer's re-flight replaces his
    // 800 with 500 (Replacement); the fillers keep the better of the two
    // (BetterOf), so pilot 106 keeps his 1000.
    private static readonly (long Pilot, string Rank, decimal Total)[] Finals =
    [
        (101, "1", 5300m), (103, "2", 3925m), (105, "3", 3900m),
        (102, "4", 3760m), (104, "5", 3400m), (106, "6", 3180m),
    ];

    private static readonly ReplayScope BaseScope = new(
        PrescriptionOnly: [(1, 1, 5, 106L)],
        FlightLess: [],
        SameRoundReflights: [(Distance, 2, 2, [104L])]);

    private static readonly Lazy<Task<(ReplayOutcome Outcome, ComparisonReport Report)>> ParityRun =
        new(() => ReplayAndCompareAsync(Fixture(), BaseScope));

    // ------------------------------------------------------------------ fixture

    private static GliderscoreFixture Fixture(
        IEnumerable<Spec>? specs = null,
        int speedTimekeepers = 2,
        IReadOnlyList<ExpectedPilotDiscards>? discards = null)
    {
        var rows = (specs ?? Specs).ToList();
        var seed = SeedDefinitionLoader.Load("20-f3b.json");

        // Parity publishes the fixture's own definition: the F3B seed with its
        // re-flight group minimum defaulted to one.
        var definition = seed with
        {
            Parameters =
            [
                .. seed.Parameters.Select(p => p.Name == "minNewGroup"
                    ? p with { DefaultValue = MeasuredValue.Of(1m) }
                    : p),
            ],
        };

        var pilots = Enumerable.Range(101, 6).Select(n => (long)n).ToList();

        return new GliderscoreFixture(
            Slug: Slug,
            Directory: "",
            Competition: new CompetitionFile(
                new CompetitionIdentity(3, "Synthetic multi-task", "F3B", "2026-01-01"),
                new CompetitionScoring(1, 0, 0),
                new FamilyRowsTable(
                    Dur: new DurFamilyRow(600m, 1m, 1, 1, 0),
                    Spd: new SpdFamilyRow(speedTimekeepers, 2))),
            Entries: new EntriesFile(
                new CompPilotsTable([.. pilots.Select(p => new CompPilotRow((int)p, null, null))]),
                new PilotsTable([.. pilots.Select(p => new PilotRow((int)p, "Pilot", p.ToString(System.Globalization.CultureInfo.InvariantCulture)))])),
            ScoresRaw: new ScoresRawFile([.. rows.Select(Row)]),
            ExpectedScores: new ExpectedScoresFile(
                rows.ToDictionary(r => KeyOf(r), r => new ExpectedCell(r.Raw, r.Norm))),
            ExpectedResult: new ExpectedResultFile(
                [.. Finals.Select(f => new ExpectedRank(f.Pilot, f.Rank))],
                Totals: [.. Finals.Select(f => new ExpectedPilotTotal(f.Pilot, f.Total))],
                UnrankedZeroOnly: [],
                ScoredWindow: new ExpectedScoredWindow(1, 2),
                Lifecycle: "finalised-full",
                ExcludedRounds: [],
                PreDropTotals: [.. Finals.Select(f => new ExpectedPreDropTotal(f.Pilot, f.Total))],
                Penalties: [.. Finals.Select(f => new ExpectedPilotPenalty(f.Pilot, 0m))],
                Discards: discards ?? [.. Finals.Select(f => new ExpectedPilotDiscards(f.Pilot, "task", [], []))],
                FieldAvailability:
                [
                    new("total", "available", "hand-computed"),
                    new("preDropTotal", "available", "hand-computed"),
                    new("penaltyDeduction", "available", "hand-computed"),
                    new("discards", "available", "hand-computed"),
                    new("places", "available", "hand-computed"),
                    new("population", "unavailable", "synthetic"),
                ]),
            Divergences: [],
            Definition: definition);
    }

    private static string KeyOf(Spec r) => $"{r.Task}/{r.Round}/{r.Group}/{r.ReFlight}/{r.Pilot}";

    private static ScoresRow Row(Spec r) => new(
        TaskNo: r.Task, RoundNo: r.Round, GroupNo: r.Group, ReFlightNo: r.ReFlight, PilotNo: r.Pilot, SeqNo: r.Seq,
        Laps: r.Task == Distance ? r.Input : 0m,
        Time1Mins: r.Task == Duration ? r.Input : 0m,
        Time1Secs: 0m, Time2Mins: 0m, Time2Secs: 0m,
        FlightScoreDeduction: 0m,
        Landing: r.Landing,
        Penalty: 0,
        OriginalRoundNo: r.OriginalRound,
        Updated: "True");

    private static async Task<(ReplayOutcome Outcome, ComparisonReport Report)> ReplayAndCompareAsync(
        GliderscoreFixture fixture, ReplayScope scope)
    {
        await AcceptanceFixture.EnsureInitializedAsync();

        var outcome = await new ReplayDriver(AcceptanceFixture.Client).ReplayAsync(fixture, scope: scope);
        var report = await Comparator.CompareAsync(
            fixture, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        return (outcome, report);
    }

    private static async Task<Exception> ReplayFailureAsync(GliderscoreFixture fixture, ReplayScope? scope = null)
    {
        await AcceptanceFixture.EnsureInitializedAsync();

        Func<Task> replay = () => new ReplayDriver(AcceptanceFixture.Client).ReplayAsync(fixture, scope: scope ?? BaseScope);

        return (await replay.Should().ThrowAsync<Exception>()).Which;
    }

    // ------------------------------------------------------------ parity replay

    [Fact]
    public async Task A_multi_task_fixture_replays_and_compares_exact_in_parity()
    {
        var (_, report) = await ParityRun.Value;

        report.RawMismatches.Should().BeEmpty(report.DiffTable());
        report.NormalisedMismatches.Should().BeEmpty(report.DiffTable());
        report.RankingMismatches.Should().BeEmpty(report.DiffTable());
        report.ConservationBreaks.Should().BeEmpty("the cells the harness arranges conserve into the published finals");
        report.UnwitnessedLedgerEntries.Should().BeEmpty();
        report.RawCellsCompared.Should().Be(Specs.Length, "every oracle key, re-flight keys included, is compared once");
        report.NormalisedCellsCompared.Should().Be(Specs.Length);
    }

    [Fact]
    public async Task The_same_pilot_in_three_tasks_gets_three_entries()
    {
        var (outcome, _) = await ParityRun.Value;

        var pilot101 = outcome.EntryIdBySlot
            .Where(kv => kv.Key.PilotNo == 101 && kv.Key.RoundNo == 1)
            .ToList();

        pilot101.Select(kv => kv.Key.TaskNo).Should().BeEquivalentTo([Duration, Distance, Speed]);
        pilot101.Select(kv => kv.Value).Distinct().Should().HaveCount(3);
        outcome.EntryIdBySlot.Should().HaveCount(Specs.Length, "one entry per row, the prescription-only slot opens none");
        outcome.EntryIdBySlot.Values.Distinct().Should().HaveCount(Specs.Length);
    }

    [Fact]
    public async Task A_sparse_group_number_replays()
    {
        var (outcome, _) = await ParityRun.Value;
        var competition = await Comparator.LoadCompetitionAsync(AcceptanceFixture.EventStore, outcome);
        var phase = competition.Phases.Single();

        outcome.GroupIdByGroup.Should().ContainKey(new ReplayGroupKey(Duration, 1, 2, 0))
            .And.ContainKey(new ReplayGroupKey(Duration, 1, 5, 0))
            .And.NotContainKey(new ReplayGroupKey(Duration, 1, 1, 0));

        // In every task-round, membership and order are the rows by SeqNo
        // (the prescription-only slot last in its group), and the same
        // GroupNo in two tasks is two groups.
        foreach (var taskRound in outcome.TaskRounds)
        {
            var engineTaskRound = phase.Rounds.Single(r => r.Ordinal == taskRound.RoundOrdinal)
                .TaskRounds.Single(t => t.Ordinal == taskRound.TaskRoundOrdinal);

            var expectedGroups = Specs
                .Where(s => s.Task == taskRound.TaskNo && s.Round == taskRound.RoundNo && s.ReFlight == 0
                            && !(s.Task == Duration && s.Round == 2 && s.Pilot == 106 && s.Group == 1))
                .Concat(taskRound is { TaskNo: Duration, RoundNo: 1 }
                    ? [new Spec(Duration, 1, 5, 0, 106, 99, 0, 0, 1, 0, 0)]
                    : [])
                .GroupBy(s => s.Group)
                .OrderBy(g => g.Key)
                .Select(g => g.OrderBy(s => s.Seq).Select(s => outcome.CompetitorByPilotNo[s.Pilot]).ToList())
                .ToList();

            var engineGroups = engineTaskRound.Groups
                .Where(g => g.Kind != GroupKind.Reflight)
                .OrderBy(g => g.Ordinal)
                .Select(g => g.CompetitorRefs.ToList())
                .ToList();

            engineGroups.Should().BeEquivalentTo(
                expectedGroups, o => o.WithStrictOrdering(),
                $"task {taskRound.TaskNo} round {taskRound.RoundNo} reads back as the rows");
        }

        outcome.GroupIdByGroup[new ReplayGroupKey(Distance, 1, 1, 0)]
            .Should().NotBe(outcome.GroupIdByGroup[new ReplayGroupKey(Speed, 1, 1, 0)], "group 1 of two tasks is two groups");
    }

    [Fact]
    public async Task A_same_round_re_flight_scores_the_class_rules_figure()
    {
        var (outcome, report) = await ParityRun.Value;
        var entries = await Comparator.LoadEntriesAsync(AcceptanceFixture.EventStore, outcome);
        var competition = await Comparator.LoadCompetitionAsync(AcceptanceFixture.EventStore, outcome);

        EntryOf(outcome, entries, Distance, 2, 2, 1, 104).Role.Should().Be(ReflightRole.Entitled);
        EntryOf(outcome, entries, Distance, 2, 2, 1, 105).Role.Should().Be(ReflightRole.Filler);
        EntryOf(outcome, entries, Distance, 2, 2, 1, 106).Role.Should().Be(ReflightRole.Filler);
        EntryOf(outcome, entries, Distance, 2, 2, 1, 104).CountsForRoundOrdinal.Should().BeNull();
        EntryOf(outcome, entries, Distance, 2, 2, 0, 104).Role.Should().Be(ReflightRole.Original);

        var reflightGroup = outcome.GroupIdByGroup[new ReplayGroupKey(Distance, 2, 2, 1)];
        var appended = competition.Phases.Single().Rounds.SelectMany(r => r.TaskRounds).SelectMany(t => t.Groups)
            .Single(g => g.Id == reflightGroup);
        appended.Kind.Should().Be(GroupKind.Reflight);
        appended.CompetitorRefs.Should().Equal(
            [.. new long[] { 104, 105, 106 }.Select(p => outcome.CompetitorByPilotNo[p])],
            "the re-flight group holds the re-flying pilots in SeqNo order");

        // The entitled 104 takes Replacement (800 becomes 500, total 3400); the
        // filler 106 takes BetterOf (keeps 1000, total 3180), not the re-flight 200.
        var scores = await Comparator.GetAsync<CompetitionScoreView>(
            AcceptanceFixture.Client, $"/competition-result?competitionRef={outcome.CompetitionId.Value}");
        ScoreOf(outcome, scores, 104).Should().Be(3400m);
        ScoreOf(outcome, scores, 106).Should().Be(3180m);

        // The original and the re-flight cells each compared against their own oracle key.
        report.NormalisedMismatches.Should().BeEmpty(report.DiffTable());
        report.NormalisedCellsCompared.Should().Be(Specs.Length);
    }

    [Fact]
    public async Task A_make_up_counts_for_its_own_task_of_its_origin_round_only()
    {
        var (outcome, _) = await ParityRun.Value;
        var entries = await Comparator.LoadEntriesAsync(AcceptanceFixture.EventStore, outcome);

        var makeUp = EntryOf(outcome, entries, Duration, 2, 1, 0, 106);
        makeUp.CountsForRoundOrdinal.Should().Be(1);
        makeUp.Role.Should().Be(ReflightRole.Entitled);

        outcome.EntryIdBySlot.Keys
            .Where(k => k.PilotNo == 106 && !(k.TaskNo == Duration && k.RoundNo == 2 && k.GroupNo == 1))
            .Select(k => entries[outcome.EntryIdBySlot[k]].CountsForRoundOrdinal)
            .Should().OnlyContain(c => c == null, "his Distance and Speed entries and his own Duration entry count for their own round");
    }

    [Fact]
    public async Task A_zero_leg_Distance_row_counts_as_a_valid_result()
    {
        var (outcome, report) = await ParityRun.Value;
        var entries = await Comparator.LoadEntriesAsync(AcceptanceFixture.EventStore, outcome);

        var zeroLeg = EntryOf(outcome, entries, Distance, 1, 2, 0, 106);
        MeasurementDigest.Resolve(zeroLeg.Flights.Single()).Metrics["legs"].Number.Should().Be(0m);

        // Pilot 105's 1000 in the two-pilot group proves the group kept its two valid results.
        report.NormalisedMismatches.Should().BeEmpty(report.DiffTable());
        outcome.EntryIdBySlot.Should().ContainKey(new ReplaySlotKey(Distance, 1, 2, 0, 105));
    }

    // -------------------------------------------------------- parallel-run replay

    [Fact]
    public async Task A_multi_task_fixture_replays_in_parallel_run_under_the_F3B_seed()
    {
        await AcceptanceFixture.EnsureInitializedAsync();

        var seed = SeedDefinitionLoader.Load("20-f3b.json");
        var fixture = Fixture();
        var ledger = new ParallelRunLedger(
            new ParallelRunPair(Slug, "20-f3b"),
            new ParallelRunSeedClass(seed.Name, seed.Version),
            new ParallelRunProvenance(
                [new ParallelRunParameterBinding("minNewGroup", 1m, "the smallest re-flight group the self-test flies")],
                [],
                []),
            []);

        var outcome = await new ReplayDriver(AcceptanceFixture.Client)
            .ReplayAsync(fixture, new ParallelRunMode(seed), BaseScope);
        var report = await ParallelRunComparator.CompareAsync(
            fixture, ledger, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        report.Verdict.Should().Be(ParallelRunVerdict.Exact, report.Render());
        report.RawCellsCompared.Should().Be(Specs.Length);
        report.NormalisedCellsCompared.Should().Be(Specs.Length);
    }

    // ------------------------------------------------------------ loud refusals

    [Fact]
    public async Task A_re_flight_without_a_registry_declaration_fails_naming_the_group()
    {
        var failure = await ReplayFailureAsync(
            Fixture(), BaseScope with { SameRoundReflights = [] });

        failure.Message.Should().Contain(Slug).And.Contain("task 2 round 2 group 2").And.Contain("sameRoundReflights");
    }

    [Fact]
    public async Task A_re_flight_group_naming_an_entitled_pilot_outside_it_fails_naming_the_group()
    {
        var failure = await ReplayFailureAsync(
            Fixture(), BaseScope with { SameRoundReflights = [(Distance, 2, 2, [101L])] });

        failure.Message.Should().Contain("task 2 round 2 group 2").And.Contain("101");
    }

    [Fact]
    public async Task A_declared_re_flight_with_no_rows_fails_naming_the_group()
    {
        var failure = await ReplayFailureAsync(
            Fixture(Specs.Where(s => s.ReFlight == 0)));

        failure.Message.Should().Contain("task 2 round 2 group 2").And.Contain("no re-flight rows");
    }

    [Fact]
    public async Task A_re_flight_number_above_one_fails_naming_the_row()
    {
        var failure = await ReplayFailureAsync(
            Fixture(Specs.Select(s => s.ReFlight == 1 && s.Pilot == 106 ? s with { ReFlight = 2 } : s)));

        failure.Message.Should().Contain("task 2 round 2 group 2 pilot 106").And.Contain("ReFlightNo 2");
    }

    [Fact]
    public async Task A_re_flight_counting_for_another_round_fails_naming_the_row()
    {
        var failure = await ReplayFailureAsync(
            Fixture(Specs.Select(s => s.ReFlight == 1 && s.Pilot == 106 ? s with { OriginalRound = 1 } : s)));

        failure.Message.Should().Contain("task 2 round 2 group 2 pilot 106").And.Contain("OriginalRoundNo 1");
    }

    [Fact]
    public async Task A_Speed_re_flight_whose_class_rule_is_silent_fails_naming_the_group()
    {
        var specs = Specs.Concat(
        [
            new Spec(Speed, 2, 1, 1, 101, 1, 0, 0, 2, 22, 1000),
            new Spec(Speed, 2, 1, 1, 102, 2, 0, 0, 2, 30, 733),
        ]);

        var failure = await ReplayFailureAsync(
            Fixture(specs), BaseScope with { SameRoundReflights = [.. BaseScope.SameRoundReflights, (Speed, 2, 1, [101L])] });

        failure.Message.Should().Contain("task 3 round 2 group 1").And.Contain("UndefinedRequiresRuling");
    }

    [Fact]
    public async Task A_missing_task_in_a_round_fails_naming_it()
    {
        var failure = await ReplayFailureAsync(Fixture(Specs.Where(s => !(s.Task == Speed && s.Round == 2))));

        failure.Message.Should().Contain(Slug).And.Contain("round 2").And.Contain("task 3").And.Contain("'C'");
    }

    [Fact]
    public async Task A_fixture_whose_task_count_differs_from_the_definition_fails_naming_both()
    {
        var failure = await ReplayFailureAsync(Fixture(Specs.Where(s => s.Task != Speed)));

        failure.Message.Should().Contain(Slug).And.Contain("TaskNo [1, 2]").And.Contain("3 task(s) per round");
    }

    [Fact]
    public async Task A_synthetic_slot_without_a_task_in_a_multi_task_fixture_fails_naming_the_slot()
    {
        var failure = await ReplayFailureAsync(
            Fixture(), BaseScope with { PrescriptionOnly = [(null, 1, 5, 106L)] });

        failure.Message.Should().Contain(Slug).And.Contain("prescriptionOnly").And.Contain("pilot 106").And.Contain("taskNo");
    }

    [Fact]
    public async Task A_Speed_timekeeper_count_other_than_one_or_two_is_refused()
    {
        var failure = await ReplayFailureAsync(Fixture(speedTimekeepers: 3));

        failure.Message.Should().Contain(Slug).And.Contain("spdNumberOfTimekeepers = 3");
    }

    // ----------------------------------------------------------- comparator guards

    [Fact]
    public async Task A_seeded_mismatch_in_one_task_fails_naming_the_task()
    {
        var (outcome, _) = await ParityRun.Value;
        const string key = "2/2/2/0/104";
        var perturbed = Fixture() with
        {
            ExpectedScores = new ExpectedScoresFile(
                new Dictionary<string, ExpectedCell>(Fixture().ExpectedScores.Scores)
                {
                    [key] = new(9m, 800m),
                }),
        };

        var report = await Comparator.CompareAsync(
            perturbed, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        var mismatch = report.RawMismatches.Should().ContainSingle().Subject;
        mismatch.Should().Match<GrainMismatch>(m => m.TaskNo == Distance && m.RoundNo == 2 && m.GroupNo == 2
            && m.ReFlightNo == 0 && m.PilotNo == 104 && m.Ours == 8m && m.Expected == 9m);
        report.DiffTable().Should().MatchRegex(@"raw\s*\|\s*2\s*\|\s*2\s*\|\s*104\s*\|.*\|\s*2\s*\|\s*0");
    }

    [Fact]
    public async Task An_oracle_key_never_compared_and_a_replay_cell_without_an_oracle_key_both_fail()
    {
        var (outcome, _) = await ParityRun.Value;
        var scores = new Dictionary<string, ExpectedCell>(Fixture().ExpectedScores.Scores);
        scores.Remove("2/2/2/1/104");
        scores["2/1/1/1/101"] = new ExpectedCell(1m, 1m);
        var perturbed = Fixture() with { ExpectedScores = new ExpectedScoresFile(scores) };

        var report = await Comparator.CompareAsync(
            perturbed, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        report.RawMismatches.Should().Contain(m => m.TaskNo == Distance && m.ReFlightNo == 1 && m.PilotNo == 104
                && Comparator.IsOrphanSlot(m), "the re-flight cell has no oracle key")
            .And.Contain(m => m.TaskNo == Distance && m.RoundNo == 1 && m.ReFlightNo == 1 && m.PilotNo == 101
                && Comparator.IsCoverageGap(m), "the oracle key was never compared");
    }

    [Fact]
    public async Task A_multi_task_oracle_that_declares_discarded_rounds_is_refused()
    {
        var (outcome, _) = await ParityRun.Value;
        var discards = Finals
            .Select(f => new ExpectedPilotDiscards(f.Pilot, "task", f.Pilot == 101 ? [2] : [], f.Pilot == 101 ? [800m] : []))
            .ToList();

        var compare = () => Comparator.CompareAsync(
            Fixture(discards: discards), outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        (await compare.Should().ThrowAsync<NotSupportedException>()).Which.Message
            .Should().Contain(Slug).And.Contain("pilot 101").And.Contain("[2]");
    }

    // ------------------------------------------------------------------- ledgers

    private static GrainMismatch RawMismatch(int taskNo, int reFlightNo = 0) =>
        new("raw", 104, 2, 2, 8m, 9m, "exact-decimal mismatch.", taskNo, reFlightNo);

    private static DivergenceEntry ParityEntry(int? task, int? reFlight = null) => new(
        "raw", 2, 2, JsonSerializer.SerializeToElement(104), "pinned", Kind: "numeric", Ours: 8m, Expected: 9m,
        Task: task, ReFlight: reFlight);

    [Fact]
    public void A_parity_ledger_entry_for_task_2_does_not_cover_task_3s_mismatch()
    {
        var entry = ParityEntry(Distance);

        entry.CoversMismatch(RawMismatch(Distance)).Should().BeTrue();
        entry.CoversMismatch(RawMismatch(Speed)).Should().BeFalse("an entry for task 2 never covers task 3's mismatch");
        entry.CoversMismatch(RawMismatch(Distance, reFlightNo: 1)).Should().BeFalse("a task entry covers its original cells unless it names the re-flight");
        ParityEntry(Distance, reFlight: 1).CoversMismatch(RawMismatch(Distance, reFlightNo: 1)).Should().BeTrue();
        ParityEntry(null).CoversMismatch(RawMismatch(Speed)).Should().BeTrue("a task-less single-task entry covers any task");
    }

    [Fact]
    public void A_parity_ledger_entry_without_a_task_fails_in_a_multi_task_fixture()
    {
        var fixture = Fixture() with { Divergences = [ParityEntry(null)] };

        var build = () => Comparator.BuildReport(fixture, [RawMismatch(Distance)], [], [], [], [], 1, 1, 1, 1);

        build.Should().Throw<InvalidOperationException>().Which.Message
            .Should().Contain(Slug).And.Contain("names no task");

        var named = fixture with { Divergences = [ParityEntry(Distance)] };
        Comparator.BuildReport(named, [RawMismatch(Distance)], [], [], [], [], 1, 1, 1, 1)
            .RawMismatches.Should().BeEmpty("the task-2 entry covers exactly the task-2 mismatch");
        Comparator.BuildReport(named, [RawMismatch(Speed)], [], [], [], [], 1, 1, 1, 1)
            .RawMismatches.Should().ContainSingle("the task-2 entry leaves task 3's mismatch standing");
    }

    private static ParallelRunDifferenceEntry ParallelEntry(int? cellTask, int cellReFlight = 0) => new(
        TriageKind: 1,
        Grain: "raw",
        Round: 2,
        Group: 2,
        PilotNo: JsonSerializer.SerializeToElement(104),
        Difference: "pinned",
        Citation: "synthetic",
        Cells: [new ParallelRunExpectedCell(2, 2, 104, 9m, 8m, cellTask, cellReFlight)]);

    [Fact]
    public void A_parallel_run_ledger_cell_for_task_2_does_not_cover_task_3s_mismatch()
    {
        var entry = ParallelEntry(Distance);
        var ledger = new ParallelRunLedger(
            new ParallelRunPair(Slug, "20-f3b"), new ParallelRunSeedClass("n", "v"),
            new ParallelRunProvenance([], [], []), [entry]);

        entry.Covers(RawMismatch(Distance)).Should().BeTrue();
        entry.Covers(RawMismatch(Speed)).Should().BeFalse("a cell for task 2 never covers task 3's mismatch");
        entry.Covers(RawMismatch(Distance, reFlightNo: 1)).Should().BeFalse("a cell names its re-flight number");

        var (untriaged, missing) = ParallelRunComparator.MatchDifferenceSets([RawMismatch(Speed)], ledger);
        untriaged.Should().ContainSingle("task 3's mismatch is outside the task-2 cell");
        missing.Should().ContainSingle("the task-2 cell is no longer witnessed");

        ParallelEntry(Distance, cellReFlight: 1).Covers(RawMismatch(Distance, reFlightNo: 1)).Should().BeTrue();
    }

    [Fact]
    public void A_parallel_run_ledger_cell_without_a_task_fails_in_a_multi_task_fixture_only()
    {
        var multi = () => ParallelEntry(null).ValidateCells(Slug, multiTask: true);

        multi.Should().Throw<InvalidOperationException>().Which.Message
            .Should().Contain(Slug).And.Contain("names no task");
        ParallelEntry(Distance).Invoking(e => e.ValidateCells(Slug, multiTask: true)).Should().NotThrow();
        ParallelEntry(null).Invoking(e => e.ValidateCells(Slug, multiTask: false))
            .Should().NotThrow("a single-task ledger needs no new field");
    }

    [Fact]
    public void A_parallel_run_excluded_cell_names_its_task()
    {
        var cell = new ParallelRunExcludedCell(2, 2, JsonSerializer.SerializeToElement(104), "reason", Task: Distance);

        cell.Covers(Distance, 2, 2, 104).Should().BeTrue();
        cell.Covers(Speed, 2, 2, 104).Should().BeFalse();
        new ParallelRunExcludedCell(2, 2, JsonSerializer.SerializeToElement(104), "reason")
            .Covers(Speed, 2, 2, 104).Should().BeTrue("a task-less cell covers any task, as every single-task ledger does");
    }

    [Fact]
    public void A_parallel_run_excluded_cell_without_a_task_fails_in_a_multi_task_fixture_only()
    {
        var cell = new ParallelRunExcludedCell(2, 2, JsonSerializer.SerializeToElement(104), "reason");

        cell.Invoking(c => c.RequireTask(Slug, multiTask: true)).Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(Slug).And.Contain("r2/g2 p104").And.Contain("names no task");
        cell.Invoking(c => c.RequireTask(Slug, multiTask: false)).Should().NotThrow();
        new ParallelRunExcludedCell(2, 2, JsonSerializer.SerializeToElement(104), "reason", Task: Distance)
            .Invoking(c => c.RequireTask(Slug, multiTask: true)).Should().NotThrow();
    }

    [Fact]
    public void Two_declared_cells_differing_only_by_task_count_as_two()
    {
        var entry = new ParallelRunDifferenceEntry(
            TriageKind: 1, Grain: "raw", Round: 2, Group: 2,
            PilotNo: JsonSerializer.SerializeToElement(104),
            Difference: "pinned", Citation: "synthetic",
            Cells:
            [
                new ParallelRunExpectedCell(2, 2, 104, 9m, 8m, Duration),
                new ParallelRunExpectedCell(2, 2, 104, 9m, 8m, Speed),
                new ParallelRunExpectedCell(2, 2, 104, 9m, 8m, Speed, ReFlight: 1),
            ]);
        var ledger = new ParallelRunLedger(
            new ParallelRunPair(Slug, "20-f3b"), new ParallelRunSeedClass("n", "v"),
            new ParallelRunProvenance([], [], []), [entry]);

        ReplayVerdict.DeclaredCellCount(ledger, "raw").Should().Be(3);
    }

    [Fact]
    public void A_third_cell_for_a_collapsed_slot_is_refused_naming_the_slot()
    {
        var competitor = new CompetitorId(Guid.NewGuid());
        var cells = new Dictionary<CompetitorId, List<TaskRoundScore>>();
        var roles = new Dictionary<(CompetitorId, int, int), ReflightRole>();
        var collapsed = new HashSet<(CompetitorId, int, int)>();

        void Add(ReflightRole role, decimal score) => Comparator.AddArrangedCell(
            cells, roles, collapsed, competitor, new TaskRoundScore("B", 2, 1, score), role, SeedF3B,
            "Destination collision at round 2 task-round 1.");

        Add(ReflightRole.Original, 800m);
        Add(ReflightRole.Entitled, 500m);
        cells[competitor].Single().Score.Should().Be(500m, "Replacement takes the re-flight");

        var third = () => Add(ReflightRole.Filler, 100m);

        third.Should().Throw<InvalidOperationException>().Which.Message
            .Should().Contain("round 2 task-round 1").And.Contain("collapsed");
    }

    // -------------------------------------------------------------- pure decodes

    private static readonly ClassDefinition SeedF3B = SeedDefinitionLoader.Load("20-f3b.json");

    private static List<(string Metric, decimal Value, int Flight)>? Capture(
        GliderscoreFixture fixture, Spec spec) =>
        ReplayDriver.CaptureInputs(fixture, SeedF3B, Row(spec))
            ?.Select(c => (c.Metric, c.Value, c.Flight)).ToList();

    [Fact]
    public void A_flown_Duration_row_captures_its_zero_and_an_unflown_one_stays_flight_less()
    {
        var fixture = Fixture();
        var zero = Specs.Single(s => s.Task == Duration && s.Round == 2 && s.Pilot == 102);

        Capture(fixture, zero).Should().BeEquivalentTo(
            [("flightTime", 0m, 1), ("landingDistance", 0m, 1)], "a flown zero is a valid result");
        ReplayDriver.CaptureInputs(fixture, SeedF3B, Row(zero) with { Updated = "False" })
            .Should().BeNull("a row not flown stays flight-less");
    }

    [Fact]
    public void A_flown_Distance_row_captures_its_laps_as_legs_even_when_zero()
    {
        var fixture = Fixture();
        var zeroLeg = Specs.Single(s => s.Task == Distance && s.Round == 1 && s.Pilot == 106);
        var flown = Specs.Single(s => s.Task == Distance && s.Round == 1 && s.Pilot == 103);

        Capture(fixture, zeroLeg).Should().BeEquivalentTo([("legs", 0m, 1)]);
        Capture(fixture, flown).Should().BeEquivalentTo([("legs", 8m, 1)]);
        ReplayDriver.CaptureInputs(fixture, SeedF3B, Row(flown) with { Updated = "False" }).Should().BeNull();
    }

    [Fact]
    public void A_Speed_row_captures_the_oracle_stored_raw_and_a_row_without_a_positive_time_stays_flight_less()
    {
        var fixture = Fixture();
        var timed = Specs.Single(s => s.Task == Speed && s.Round == 1 && s.Pilot == 106);
        var noTime = Specs.Single(s => s.Task == Speed && s.Round == 1 && s.Pilot == 104);

        Capture(fixture, timed).Should().BeEquivalentTo([("courseTime", 32m, 1)]);
        Capture(fixture, noTime).Should().BeNull("the seed rejects a captured 0");
        ReplayDriver.CaptureInputs(fixture, SeedF3B, Row(timed) with { Updated = "False" }).Should().BeNull();
    }

    [Fact]
    public void The_Speed_capture_refuses_a_missing_Spd_row_and_an_unmodelled_timekeeper_count()
    {
        var timed = Specs.Single(s => s.Task == Speed && s.Round == 1 && s.Pilot == 106);
        var noSpd = Fixture() with
        {
            Competition = Fixture().Competition with { FamilyRows = new FamilyRowsTable(Dur: Fixture().Competition.FamilyRows.Dur) },
        };

        var missing = () => Capture(noSpd, timed);
        var three = () => Capture(Fixture(speedTimekeepers: 3), timed);

        missing.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("no Spd family row");
        three.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("spdNumberOfTimekeepers = 3");
        Capture(Fixture(speedTimekeepers: 1), timed).Should().NotBeNull("one timekeeper is modelled");
    }

    [Fact]
    public void The_Duration_capture_still_refuses_two_timekeepers()
    {
        var fixture = Fixture();
        var twoTimers = fixture with
        {
            Competition = fixture.Competition with
            {
                FamilyRows = fixture.Competition.FamilyRows with { Dur = fixture.Competition.FamilyRows.Dur! with { DurNumberOfTimekeepers = 2 } },
            },
        };

        var capture = () => Capture(twoTimers, Specs.First(s => s.Task == Duration));

        capture.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("durNumberOfTimekeepers = 2");
    }

    [Fact]
    public void A_registry_slot_names_its_task_in_a_multi_task_fixture_and_defaults_to_the_sole_task_otherwise()
    {
        var slot = new List<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> { (null, 1, 5, 106L), (2, 1, 5, 107L) };
        var fixture = Fixture();

        var multi = () => ReplayDriver.SyntheticSlotsOf(slot, fixture, [1, 2, 3], "flightLess");

        multi.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("pilot 106").And.Contain("taskNo");
        ReplayDriver.SyntheticSlotsOf(slot, fixture, [5], "flightLess")
            .Should().Equal([(5, 1, 5, 106L), (2, 1, 5, 107L)], "a single-task fixture's task-less slot is its sole task");
    }

    // ------------------------------------------------------------------- helpers

    private static Entry EntryOf(
        ReplayOutcome outcome,
        IReadOnlyDictionary<EntryId, Entry> entries,
        int taskNo, int roundNo, int groupNo, int reFlightNo, long pilotNo) =>
        entries[outcome.EntryIdBySlot[new ReplaySlotKey(taskNo, roundNo, groupNo, reFlightNo, pilotNo)]];

    private static decimal ScoreOf(ReplayOutcome outcome, CompetitionScoreView scores, long pilotNo) =>
        scores.Scores.Single(s => s.CompetitorRef == outcome.CompetitorByPilotNo[pilotNo]).Score;
}

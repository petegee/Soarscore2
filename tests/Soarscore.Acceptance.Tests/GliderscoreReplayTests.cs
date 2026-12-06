using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// Replays every active registry fixture in every mode it declares and
/// compares it to GliderScore exactly: one test per fixture and mode, named
/// <c>&lt;slug&gt; / &lt;mode&gt;[ / &lt;seed&gt;]</c>. Adding a fixture means a
/// registry entry and its folder; the test appears on its own. Fixture-specific
/// extras below share each fixture's replay with the registry-driven test.
/// </summary>
[Trait("Category", "gliderscore")]
public sealed class GliderscoreReplayTests
{
    // One representative fixture per competition class, chosen for the feature
    // each witnesses; the fast local run replays only these.
    private static readonly HashSet<string> SmokeSlugs =
    [
        "f3b-international",
        "f3j-international",
        "f3k-southern-fling",
        "f5j-christchurch-2019",
        "f5k-nz-nats-2025",
        "ales-nz-nats-2020",
        "ales-radian-nz-nats-2022",
        "eres-nz-nats-2024",
        "eres-nz-nats-2025",
        "premier-duration-nz-nats-2020",
    ];

    public static IEnumerable<TheoryDataRow<string, string, string>> Cases() =>
        CorpusReplayRegistry.ManifestEntries()
            .Where(entry => entry.Status == "active")
            .SelectMany(entry => entry.Modes.Select(mode =>
                new TheoryDataRow<string, string, string>(entry.Slug, mode.Mode, mode.Seed ?? string.Empty)
                {
                    TestDisplayName = mode.DisplayName(entry.Slug),
                    Traits = SmokeSlugs.Contains(entry.Slug)
                        ? new Dictionary<string, HashSet<string>> { ["Tier"] = ["smoke"] }
                        : [],
                }));

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Replay_matches_GliderScore(string slug, string mode, string seed)
    {
        var entry = CorpusReplayRegistry.ManifestEntries().Single(e => e.Slug == slug);
        var declared = entry.Modes.Single(m => m.Mode == mode && (m.Seed ?? string.Empty) == seed);

        if (mode == "parity")
        {
            var run = await GliderscoreRuns.ParityAsync(slug);
            ReplayVerdict.AssertParity(run.Fixture, run.Report, entry, declared, run.PhaseDrawnWarnings);
        }
        else
        {
            var run = await GliderscoreRuns.ParallelRunAsync(slug, seed);
            ReplayVerdict.AssertParallelRun(run.Fixture, run.Ledger, run.Report, declared, run.PhaseDrawnWarnings);
        }
    }

    [Fact]
    public async Task Replaying_a_fixture_twice_in_one_run_issues_identical_commands_and_compares_exact()
    {
        var fixture = FixtureLoader.Load("ales-sample-comp");
        var entry = CorpusReplayRegistry.ManifestEntries().Single(e => e.Slug == fixture.Slug);
        var mode = entry.Modes.Single(m => m.Mode == "parity");

        var (first, firstReport) = await GliderscoreRuns.ReplayAndCompareAsync(fixture);
        var (second, secondReport) = await GliderscoreRuns.ReplayAndCompareAsync(fixture);
        var firstWarnings = await GliderscoreRuns.PhaseDrawnWarningCountAsync(first.CompetitionId);
        var secondWarnings = await GliderscoreRuns.PhaseDrawnWarningCountAsync(second.CompetitionId);

        second.CompetitionId.Should().NotBe(
            first.CompetitionId, "the second replay is a fresh competition in the same store");
        first.CommandsIssued.Should().BePositive("a replay that issues no commands replayed nothing");
        second.CommandsIssued.Should().Be(
            first.CommandsIssued,
            "two replays of one fixture issue identical command sequences; a difference means state bled across replays");

        ReplayVerdict.AssertParity(fixture, firstReport, entry, mode, firstWarnings);
        ReplayVerdict.AssertParity(fixture, secondReport, entry, mode, secondWarnings);
    }

    [Fact]
    public async Task A_perturbed_oracle_cell_fails_naming_the_slug_grain_and_cell()
    {
        var fixture = FixtureLoader.Load("ales-sample-comp");
        var entry = CorpusReplayRegistry.ManifestEntries().Single(e => e.Slug == fixture.Slug);
        var mode = entry.Modes.Single(m => m.Mode == "parity");

        var (key, cell) = fixture.ExpectedScores.Scores.First(c => c.Value.RawScore != 0m);
        var perturbed = fixture with
        {
            ExpectedScores = new ExpectedScoresFile(
                new Dictionary<string, ExpectedCell>(fixture.ExpectedScores.Scores)
                {
                    [key] = cell with { RawScore = cell.RawScore + 1m },
                }),
        };

        var (outcome, report) = await GliderscoreRuns.ReplayAndCompareAsync(perturbed);
        var warnings = await GliderscoreRuns.PhaseDrawnWarningCountAsync(outcome.CompetitionId);

        var assertion = () => ReplayVerdict.AssertParity(perturbed, report, entry, mode, warnings);

        var cellParts = key.Split('/');
        assertion.Should().Throw<Exception>()
            .Which.Message.Should()
            .Contain("ales-sample-comp / parity")
            .And.Contain("raw")
            .And.MatchRegex($@"raw\s*\|\s*{cellParts[1]}\s*\|\s*{cellParts[2]}\s*\|\s*{cellParts[4]}\s*\|");
    }

    // The GS team ladder, pinned verbatim so expected-teams.json cannot drift
    // silently. Counted pilots compare as a set, never in GS's trim order.
    private static readonly (int Team, string Rank, decimal TeamScore, long[] CountedPilots)[] F3JInternationalLadder =
    [
        (5, "1", 44471.7m, [62, 56, 21]),
        (4, "2", 43413.6m, [47, 22, 11]),
        (3, "3", 43229.1m, [26, 12, 28]),
        (7, "4", 42670.6m, [49, 54, 46]),
        (1, "5", 41194.4m, [30, 29, 42]),
        (8, "6", 41127.6m, [13, 3, 2]),
        (2, "7", 38068.6m, [32, 52, 44]),
        (6, "8", 37094.3m, [43, 39, 7]),
    ];

    [Fact]
    public async Task F3jInternational_reproduces_the_pinned_GS_team_ladder()
    {
        var run = await GliderscoreRuns.ParityAsync("f3j-international");
        var oracle = run.Fixture.ExpectedTeams;

        oracle.Should().NotBeNull("f3j-international carries the GS team ladder");
        oracle.Standings.Should().HaveCount(F3JInternationalLadder.Length);
        oracle.Standings.Select(s => s.Team).Should().OnlyHaveUniqueItems();

        var byTeam = oracle.Standings.ToDictionary(s => s.Team);

        foreach (var (team, rank, teamScore, countedPilots) in F3JInternationalLadder)
        {
            byTeam.Should().ContainKey(team);
            byTeam[team].Rank.Should().Be(rank, $"team {team}'s GS rank");
            byTeam[team].TeamScore.Should().Be(teamScore, $"team {team}'s GS team score");
            byTeam[team].CountedPilots.Should().BeEquivalentTo(countedPilots, $"team {team}'s counted pilots");
        }

        run.Report.LadderStandingsCompared.Should().Be(F3JInternationalLadder.Length);
        run.Report.TeamGrainMismatches.Should().BeEmpty(run.Report.DiffTable());
    }

    [Fact]
    public async Task F5kNiRound2_pins_the_round_6_snapshot_totals_and_zero_only_pilot_88()
    {
        var run = await GliderscoreRuns.ParityAsync("f5k-ni-round-2");
        var oracle = run.Fixture.ExpectedResult;

        oracle.Totals.Should().NotBeNull();
        oracle.Totals!.Select(t => (t.PilotNo, t.Total)).Should().BeEquivalentTo(
            new (long, decimal)[]
            {
                (80, 5000.000m), (75, 4928.100m), (82, 4796.100m), (79, 4359.900m), (102, 4319.200m),
            },
            "the round-6 snapshot totals");

        oracle.Ranks.Should().HaveCount(5);
        oracle.UnrankedZeroOnly.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(
                new { PilotNo = 88L, Total = 0.000m }, "pilot 88 is registered but never flew");
        oracle.ScoredWindow.Should().NotBeNull();
        oracle.ScoredWindow!.FirstRound.Should().Be(1);
        oracle.ScoredWindow.LastRound.Should().Be(6);
        oracle.ExcludedRounds.Should().BeEquivalentTo([7, 8, 9, 10], "rounds 7-10 are excluded placeholder stubs");

        run.Report.RankingMismatches.Should().BeEmpty(run.Report.DiffTable());
    }

    [Fact]
    public async Task F5kNiRound2_compares_only_the_six_scored_rounds_of_the_ten_round_source()
    {
        var run = await GliderscoreRuns.ParityAsync("f5k-ni-round-2");

        run.Report.OracleCells.Should().Be(55, "the ten-round source record stays intact");
        run.Report.RawCellsCompared.Should().Be(35, "30 flown cells plus pilot 88's five flight-less zeros");
        run.Report.NormalisedCellsCompared.Should().Be(35);
    }

    // GS persists NormalisedScore through a binary32 cast. Re-rounding the
    // cast value to 1 dp must give back the stored value for every scored
    // cell, or the oracle's own storage would be lossy and exact comparison
    // unsound. The two pins keep the property from going vacuous.
    [Fact]
    public void F5jChristchurch2019_oracle_survives_the_float32_persist_cast()
    {
        const int expectedScoredCells = 162;
        const int expectedCastResidue = 99;

        var scored = FixtureLoader.Load("f5j-christchurch-2019").ExpectedScores.Scores.Values
            .Where(cell => cell.NormalisedScore != 0m)
            .ToList();

        scored.Should().HaveCount(expectedScoredCells);

        var residue = 0;

        foreach (var cell in scored)
        {
            var exact = (double)cell.NormalisedScore;
            var asFloat = (float)exact;

            if (!((double)asFloat).Equals(exact))
            {
                residue++;
            }

            Math.Round((decimal)(double)asFloat, 1, MidpointRounding.AwayFromZero)
                .Should().Be(cell.NormalisedScore, "the binary32 cast re-rounds to the stored 1 dp value");
        }

        residue.Should().Be(
            expectedCastResidue,
            "a different cast-residue count means the binary32 arithmetic shifted");
    }

    // GS persists the clamp row's computed raw unfloored; the seed floors a
    // negative task raw to 0 (F5J 5.5.11.12 f: a negative score is recorded as zero).
    [Fact]
    public async Task F5jNzSouthIsland_parallel_run_witnesses_the_rulebook_floor_row()
    {
        var run = await GliderscoreRuns.ParallelRunAsync("f5j-nz-south-island", "31-f5j-gliderscore");

        var rawDifferences = run.Report.ComputedDifferences.Where(m => m.Grain == "raw").ToList();

        rawDifferences.Should().ContainSingle(
            "the clamp row is the pair's only raw-grain difference").Which.Should().BeEquivalentTo(
            new
            {
                RoundNo = 3,
                GroupNo = 3,
                PilotNo = 99L,
                Ours = 0m,
                Expected = -2026.0m,
            },
            "GS persists -2026.0 unfloored while the seed run floors it to 0");
    }

    [Fact]
    public async Task A_perturbed_warning_pin_fails_naming_the_slug_and_mode()
    {
        var run = await GliderscoreRuns.ParallelRunAsync("f3b-nz-series-2", "20-f3b");
        var entry = CorpusReplayRegistry.ManifestEntries().Single(e => e.Slug == run.Fixture.Slug);
        var declared = entry.Modes.Single(m => m.Mode == "parallel-run");

        declared.WarningCount.Should().Be(run.PhaseDrawnWarnings, "the registry pins the measured count");

        var perturbed = declared with { WarningCount = declared.WarningCount + 1 };
        var assertion = () => ReplayVerdict.AssertParallelRun(
            run.Fixture, run.Ledger, run.Report, perturbed, run.PhaseDrawnWarnings);

        assertion.Should().Throw<Exception>().Which.Message.Should()
            .Contain("f3b-nz-series-2 / parallel-run / 20-f3b").And.Contain("PhaseDrawn warnings");
    }

    [Theory]
    [InlineData("f3b-international")]
    [InlineData("f3b-nz-series-2")]
    [InlineData("f3b-nz-ni-series-3")]
    [InlineData("f3b-nz-ni-round-2")]
    public async Task F3b_undersized_groups_are_drawn_with_one_warning_each_and_never_refused(string slug)
    {
        var run = await GliderscoreRuns.ParallelRunAsync(slug, "20-f3b");

        var drawn = new Dictionary<(int Task, int Round, int Group), HashSet<long>>();

        void Add(int task, int round, int group, long pilot)
        {
            if (!drawn.TryGetValue((task, round, group), out var pilots))
            {
                drawn[(task, round, group)] = pilots = [];
            }

            pilots.Add(pilot);
        }

        // A make-up row (flown in another round than it counts for) is not part of the draw,
        // unless its pilot also has a regular row for that original round and task: then it is
        // a dummy, which completes its group.
        var rows = run.Fixture.ScoresRaw.Rows;
        bool IsDummy(ScoresRow r) => r.OriginalRoundNo != r.RoundNo && r.ReFlightNo == 0 && rows.Any(o =>
            o.PilotNo == r.PilotNo && o.TaskNo == r.TaskNo && o.RoundNo == r.OriginalRoundNo && o.OriginalRoundNo == o.RoundNo && o.ReFlightNo == 0);
        var dummyCount = 0;
        foreach (var row in rows.Where(r => r.OriginalRoundNo == r.RoundNo || r.ReFlightNo > 0))
        {
            Add(row.TaskNo, row.RoundNo, row.GroupNo, row.PilotNo);
        }

        foreach (var dummy in rows.Where(IsDummy))
        {
            Add(dummy.TaskNo, dummy.RoundNo, dummy.GroupNo, -(++dummyCount));
        }

        foreach (var slot in (CorpusReplayRegistry.PrescriptionOnlySlots().GetValueOrDefault(slug) ?? [])
            .Concat(CorpusReplayRegistry.FlightLessSlots().GetValueOrDefault(slug) ?? []))
        {
            Add(slot.TaskNo!.Value, slot.RoundNo, slot.GroupNo, slot.PilotNo);
        }

        var tasks = SeedDefinitionLoader.Load("20-f3b.json").Phases[0].Tasks;
        int MinimumFor(int task) =>
            (int)((NumberOrParam.Literal)tasks[task - 1].Group!.MinPerGroup).Value;

        var undersized = drawn.Count(g => g.Value.Count < MinimumFor(g.Key.Task));

        run.PhaseDrawnWarnings.Should().Be(
            undersized, "each group below its task's seed minimum is scheduled with one recorded warning");
        drawn.Values.Should().OnlyContain(g => g.Count >= 2, "no fixture group is below the two-pilot floor");
    }

    private static Uri Rel(string url) => new(url, UriKind.Relative);

    // Comp 118 round 3 Distance group 6: pilot 77 (Joe) flies beside a dummy that pilot 102
    // (Steve) flew. The task-round views report RawScore as the normalised score and
    // PreNormalisationScore as the raw one.
    [Fact]
    public async Task F3bNzNiRound2_shows_Steves_flight_as_a_reference_only_Dummy_A_beside_Joe_and_never_for_Steve()
    {
        var (outcome, _) = await GliderscoreRuns.ReplayAndCompareAsync(FixtureLoader.Load("f3b-nz-ni-round-2"));
        var steve = outcome.CompetitorByPilotNo[102];
        var joe = outcome.CompetitorByPilotNo[77];
        var distance = outcome.TaskRounds.Single(t => t is { RoundNo: 3, TaskNo: 2 });
        var group = outcome.GroupIdByGroup.Single(kv => kv.Key is { TaskNo: 2, RoundNo: 3, GroupNo: 6, ReFlightNo: 0 }).Value;
        var competition = outcome.CompetitionId.Value;

        var views = await ApiClient.GetAsync<IReadOnlyList<GroupScoreView>>(
            AcceptanceFixture.Client,
            Rel($"/task-round-result?competitionRef={competition}&phaseOrdinal={outcome.PhaseOrdinal}"
            + $"&roundOrdinal={distance.RoundOrdinal}&taskRoundOrdinal={distance.TaskRoundOrdinal}"));
        var view = views.Single(v => v.GroupRef == group);
        var dummy = view.Results.Should().ContainSingle(r => r.ReferenceOnly).Subject;
        var real = view.Results.Single(r => !r.ReferenceOnly);
        dummy.Label.Should().Be("Dummy A");
        dummy.CompetitorRef.Should().NotBe(steve).And.NotBe(joe);
        dummy.RawScore.Should().Be(437.5m, "7 legs against Joe's 16");
        (dummy.PreNormalisationScore * 16m).Should().Be(real.PreNormalisationScore * 7m, "the dummy kept its 7 legs raw");
        real.CompetitorRef.Should().Be(joe);
        real.RawScore.Should().Be(1000m);

        var scores = await ApiClient.GetAsync<CompetitionScoreView>(
            AcceptanceFixture.Client, Rel($"/competition-result?competitionRef={competition}"));
        scores.Scores.Select(x => x.CompetitorRef).Should().BeEquivalentTo(outcome.CompetitorByPilotNo.Values, "the dummy is in no standing");

        var sheet = await ApiClient.GetAsync<CompetitionView>(AcceptanceFixture.Client, Rel($"/competition?id={competition}"));
        var drawnGroup = sheet.Competition.Phases.SelectMany(p => p.Rounds).SelectMany(r => r.TaskRounds)
            .SelectMany(tr => tr.Groups).Single(g => g.Id == group);
        drawnGroup.Dummies.Should().ContainSingle().Which.Should().Be(new DummySlot("Dummy A", steve));
        drawnGroup.CompetitorRefs.Should().Equal(joe);

        var matrix = await ApiClient.GetAsync<DrawMatrixView>(
            AcceptanceFixture.Client,
            Rel($"/draw-matrix?competitionRef={competition}&fromRound={distance.RoundOrdinal}&toRound={distance.RoundOrdinal}"));
        matrix.Groups.Single(g => g.GroupRef == group).CompetitorRefs.Should().Equal(joe);
        // Steve and Joe both fly round 3's Speed group, so the one meeting is that group's.
        matrix.Entries.Single(e => (e.CompetitorA == steve && e.CompetitorB == joe) || (e.CompetitorA == joe && e.CompetitorB == steve))
            .Count.Should().Be(1, "the dummy flight adds no Steve-Joe meeting");
    }

    [Fact]
    public void Display_names_follow_slug_mode_and_seed()
    {
        Cases().Select(row => row.TestDisplayName).Should().Contain(
            ["ales-sample-comp / parity", "f3j-international / parallel-run / 50-f3j"]);
    }
}

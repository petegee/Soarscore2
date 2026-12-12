// A whole GliderScore fixture as Gherkin, using ReplayDriver's command payloads, then a
// cell-for-cell self-check, literal placings and the three-grain comparison.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
// The Domain's PublishedClassDefinition also declares a Comparator (the class-
// definition ingestion one) — this file means the replay harness's.
using Comparator = Soarscore.Acceptance.Tests.Support.Gliderscore.Comparator;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class RecordingAGliderscoreFixtureSteps
{
    private const string CdName = "Gliderscore literal record";

    [GeneratedRegex(@"^(\d+):(\d{1,2})$")]
    private static partial Regex MmssPattern { get; }

    // The citation tokens a ledgered reason must carry; the same rule
    // ReplayVerdict enforces over the committed ledger.
    [GeneratedRegex(@"\bD[1-6]\b|\btrap\s*3\b|\bR1\b|\bT1\b|\bA1\b")]
    private static partial Regex TriageCitationPattern { get; }

    [GeneratedRegex(@"\bT1\b", RegexOptions.IgnoreCase)]
    private static partial Regex T1CitationPattern { get; }

    [GeneratedRegex(@"\bR1\b", RegexOptions.IgnoreCase)]
    private static partial Regex R1CitationPattern { get; }

    // The slot family's two zero-row markers.
    private const string MarkerNoFlight = "no flight";
    private const string MarkerZeroUnrecorded = "zero (unrecorded)";

    // The seven raw columns GliderScore packs per Scores row, in slot order.
    private static readonly string[] RawSlotColumns =
    [
        "Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs", "Landing", "FlightScoreDeduction",
    ];

    private GliderscoreFixture fixture = null!;
    private CompetitionId competitionId;
    private int phaseOrdinal;
    private string runSlug = "";
    private string contentHash = "";
    private readonly Dictionary<(int RoundNo, int GroupNo), GroupId> groupIdByRoundAndGroup = [];
    private readonly Dictionary<(int RoundNo, int GroupNo, long PilotNo), EntryId> entryIdBySlot = [];
    private readonly Dictionary<long, CompetitorId> competitorByPilotNo = [];
    private Dictionary<long, string> pilotNameByNo = [];          // from entries.json
    private readonly Dictionary<int, string> taskCodeByRoundNo = [];
    private Dictionary<int, int> roundOrdinalByRoundNo = [];
    private readonly List<EnteredRow> enteredRows = [];                    // tables as entered
    private readonly HashSet<string> enteredTableColumns = [];             // union of the tables' headers

    // Set by the slot entry arm; the self-check's slot arm branches on it.
    private bool slotFamilyTables;
    private int commandsIssued;                                   // honesty only, unasserted
    private ReplayOutcome outcome = null!;

    // One entry-block row as the table carries it. Time is null for "no flight";
    // Laps/Height/Penalty are null when the column is absent.
    private sealed record EnteredRow(
        long PilotNo, string PilotName, int RoundNo,
        string? Time, string? Landing, string? Laps, string? Height, string? Penalty,
        string? Task, IReadOnlyList<string?> SlotCells);

    // ----------------------------------------------------------------- Given

    [Given(@"^the GliderScore fixture ""(.+)"" is loaded for literal recording$")]
    public void GivenTheGliderScoreFixtureIsLoadedForLiteralRecording(string slug)
    {
        this.fixture = FixtureLoader.Load(slug);

        FixtureLoader.ActiveSlugs().Should().Contain(slug,
            $"the literal record covers active corpus fixtures only, and '{slug}' must be one of them");

        this.pilotNameByNo = this.fixture.Entries.Pilots.Rows
            .ToDictionary(p => (long)p.PilotNo, p => $"{p.FirstName} {p.LastName}");

        this.pilotNameByNo.Values.Should().OnlyHaveUniqueItems(
            "the name-keyed entry and placings steps require unique pilot names");
    }

    [Given("^its class definition is published and a competition created$")]
    public async Task GivenItsClassDefinitionIsPublishedAndACompetitionCreated()
    {
        this.contentHash = await PostAsync<string>(
            "/publish-class-definition", new PublishClassDefinition(this.fixture.Definition));

        this.contentHash.Should().NotBeEmpty(
            "the content hash is the adoption anchor /create-competition copies the definition from");

        this.runSlug = Guid.NewGuid().ToString("N");
        var compDate = string.IsNullOrWhiteSpace(this.fixture.Competition.Identity.CompDate)
            ? new DateOnly(2000, 1, 1)
            : DateOnly.Parse(this.fixture.Competition.Identity.CompDate.Split(' ')[0], CultureInfo.InvariantCulture);

        this.competitionId = await PostAsync<CompetitionId>(
            "/create-competition",
            new CreateCompetition(
                $"{this.fixture.Competition.Identity.CompName} (literal {this.runSlug})",
                CdName,
                compDate,
                compDate,
                this.contentHash));
    }

    [Given(@"^its (\d+) pilots are registered under their fixture names$")]
    public async Task GivenItsPilotsAreRegisteredUnderTheirFixtureNames(int pilotCount)
    {
        this.fixture.Entries.CompPilots.Rows.Length.Should().Be(pilotCount,
            $"the feature file pins '{this.fixture.Slug}' at {pilotCount} registered pilots — a different count must force a feature-file revisit, not a silent pass");

        foreach (var row in this.fixture.Entries.CompPilots.Rows)
        {
            var personId = await PostAsync<PersonId>(
                "/register-person",
                new RegisterPerson(
                    this.pilotNameByNo[row.PilotNo],
                    new ContactDetails
                    {
                        Email = $"gliderscore-literal-{this.runSlug}-pilot-{row.PilotNo}@example.com".ToLowerInvariant(),
                    },
                    null));

            this.competitorByPilotNo[row.PilotNo] = await PostAsync<CompetitorId>(
                "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [Given(@"^the draw is prescribed as (\d+) rounds? of one group in flying order and accepted$")]
    public async Task GivenTheDrawIsPrescribedAsRoundsOfOneGroupInFlyingOrderAndAccepted(int roundCount)
    {
        // Asserted loudly: a fixture whose draw varies needs literal draw tables, never a
        // silent mis-prescription.
        var rows = this.fixture.ScoresRaw.Rows;

        rows.Where(r => r.ReFlightNo != 0 || r.OriginalRoundNo != r.RoundNo).Should().BeEmpty(
            "a re-flight row is the draw-table widening gate (story 'Before starting' (c)) — literal draw tables must be authored first");

        var roundNos = rows.Select(r => r.RoundNo).Distinct().Order().ToList();
        roundNos.Should().HaveCount(roundCount,
            $"the feature text prescribes {roundCount} rounds");
        roundNos.Should().Equal([.. Enumerable.Range(1, roundCount)],
            "the fixture's RoundNo is contiguous from 1, so it doubles as the engine's round ordinal");

        foreach (var roundNo in roundNos)
        {
            var roundRows = rows.Where(r => r.RoundNo == roundNo).ToList();

            roundRows.Select(r => r.GroupNo).Distinct().Should().ContainSingle(
                $"the feature text prescribes one group per round; round {roundNo} carries more");

            roundRows.Select(r => r.SeqNo).Should().OnlyHaveUniqueItems(
                $"round {roundNo}'s flying order (SeqNo) must be unambiguous");
        }

        var flyingOrderByRound = roundNos.ToDictionary(
            roundNo => roundNo,
            roundNo => rows.Where(r => r.RoundNo == roundNo).OrderBy(r => r.SeqNo).Select(r => r.PilotNo).ToList());

        foreach (var roundNo in roundNos.Skip(1))
        {
            flyingOrderByRound[roundNo].Should().Equal(flyingOrderByRound[roundNos[0]],
                $"the feature text omits draw tables on the claim that the flying order never varies; round {roundNo} breaks it");
        }

        // The per-round task schedule, derived as ReplayDriver does; empty for the duration family.
        var schedule = ReplayDriver.TaskByRound(this.fixture);

        if (schedule.Count > 0)
        {
            schedule.Keys.Should().BeEquivalentTo(roundNos,
                "every prescribed round must have a task-schedule row, and vice versa");

            var declaredCodes = this.fixture.Definition.Phases.Single()
                .Tasks.Select(t => t.Code)
                .ToHashSet();
            var unknownCodes = schedule.Values.Distinct().Where(code => !declaredCodes.Contains(code)).ToList();
            unknownCodes.Should().BeEmpty(
                $"the fixture's task schedule names task code(s) [{string.Join(", ", unknownCodes)}] that the published definition's phase tasks do not declare — prescribing a task the catalogue does not carry is an authoring error");
        }

        // Duration family: every prescribed round has a null TaskRef. List order is flying order.
        var prescribedRounds = roundNos
            .Select(roundNo => new PrescribedRound(
                TaskRef: schedule.GetValueOrDefault(roundNo),
                Groups:
                [
                    new PrescribedGroup(
                        [.. flyingOrderByRound[roundNo].Select(p => this.competitorByPilotNo[p])]),
                ]))
            .ToList();

        await PostAsync<CompetitionId>("/prescribe-draw", new PrescribeDraw(this.competitionId, prescribedRounds, CdName));
        await PostAsync<CompetitionId>("/accept-draw", new AcceptDraw(this.competitionId));

        this.roundOrdinalByRoundNo = roundNos
            .Select((roundNo, index) => (roundNo, ordinal: index + 1))
            .ToDictionary(pair => pair.roundNo, pair => pair.ordinal);

        // Read the drawn structure back, keyed by fixture RoundNo/GroupNo/PilotNo, not engine ordinals.
        var view = await ApiClient.GetAsync<CompetitionView>(
            AcceptanceFixture.Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        this.phaseOrdinal = phase.Ordinal;
        var roundsAscending = phase.Rounds.OrderBy(r => r.Ordinal).ToList();

        roundsAscending.Should().HaveCount(roundCount,
            "the prescribed draw must read back with one round per fixture round");

        foreach (var roundNo in roundNos)
        {
            var taskRound = roundsAscending[this.roundOrdinalByRoundNo[roundNo] - 1].TaskRounds.Single();
            this.taskCodeByRoundNo[roundNo] = taskRound.TaskRef;
            this.groupIdByRoundAndGroup[(roundNo, 1)] = taskRound.Groups.OrderBy(g => g.Ordinal).Single().Id;
        }

        if (schedule.Count > 0)
        {
            var taskMismatches = schedule
                .Where(kv => this.taskCodeByRoundNo.GetValueOrDefault(kv.Key) != kv.Value)
                .Select(kv =>
                    $"round {kv.Key}: drawn '{this.taskCodeByRoundNo.GetValueOrDefault(kv.Key) ?? "<none>"}' vs prescribed '{kv.Value}'")
                .Concat(this.taskCodeByRoundNo.Keys.Except(schedule.Keys)
                    .Select(roundNo => $"round {roundNo}: drawn '{this.taskCodeByRoundNo[roundNo]}' but no task prescribed"))
                .ToList();

            taskMismatches.Should().BeEmpty(
                "the drawn task-rounds must carry the prescribed TaskRefs — _taskCodeByRoundNo must equal the schedule exactly (round → task code)"
                + (taskMismatches.Count > 0
                    ? $":{Environment.NewLine}{string.Join(Environment.NewLine, taskMismatches)}"
                    : string.Empty));
        }
    }

    // ------------------------------------------------------------------ When

    [When("^(.+) enters his scores$")]
    public async Task WhenEntersHisScores(string pilotName, Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var matches = this.pilotNameByNo.Where(kv => kv.Value == pilotName).ToList();
        matches.Should().HaveCount(1,
            $"unknown pilot name '{pilotName}' — the fixture's pilots are [{string.Join(", ", this.pilotNameByNo.Values.Order())}]");
        var pilotNo = matches.Single().Key;

        // Duration tables carry a Time column, slot tables Slot 1..7; both or neither
        // is an authoring error.
        var hasTime = table.Header.Contains("Time");
        var hasSlots = table.Header.Contains("Slot 1");

        (hasTime || hasSlots).Should().BeTrue(
            $"round table for {pilotName} carries neither a Time nor a Slot 1 column — the entry form is one family per table (duration: Time/Landing; slot: Task/Slot 1..Slot 7/Penalty)");

        (hasTime && hasSlots).Should().BeFalse(
            $"round table for {pilotName} carries BOTH a Time and a Slot 1 column — the entry form is one family per table (duration: Time/Landing; slot: Task/Slot 1..Slot 7/Penalty)");

        if (hasSlots)
        {
            await WhenEntersSlotFamilyScores(pilotName, pilotNo, table);
            return;
        }

        // One step for every family: each table shows only the columns it uses.
        // Task is accepted and ignored.
        string[] unionColumns = ["Round", "Task", "Laps", "Time", "Landing", "Height", "Penalty"];
        var unknownColumns = table.Header.Where(h => !unionColumns.Contains(h)).ToList();
        unknownColumns.Should().BeEmpty(
            $"unknown column(s) [{string.Join(", ", unknownColumns)}] — the union column set is [{string.Join(", ", unionColumns)}]");

        this.enteredTableColumns.UnionWith(table.Header);

        foreach (var row in table.Rows)
        {
            var roundNo = int.Parse(row["Round"], CultureInfo.InvariantCulture);

            var timeCell = row["Time"];
            var timeMatch = MmssPattern.Match(timeCell);
            var isMarker = timeCell == "no flight";

            (isMarker || timeMatch.Success).Should().BeTrue(
                $"round {roundNo}, {pilotName}: Time cell '{timeCell}' is neither 'no flight' nor m:ss");

            var flightSeconds = isMarker
                ? (decimal?)null
                : decimal.Parse(timeMatch.Groups[1].Value, CultureInfo.InvariantCulture) * 60m
                  + decimal.Parse(timeMatch.Groups[2].Value, CultureInfo.InvariantCulture);

            var landing = table.Header.Contains("Landing") ? row["Landing"] : null;
            var landingValue = 0m;

            if (flightSeconds is not null)
            {
                landing.Should().NotBeNull(
                    $"round {roundNo}, {pilotName}: a flown row must carry a Landing cell");

                decimal.TryParse(landing, NumberStyles.Number, CultureInfo.InvariantCulture, out landingValue).Should()
                    .BeTrue($"round {roundNo}, {pilotName}: Landing cell '{landing}' must be an invariant decimal");
            }

            var groupId = this.groupIdByRoundAndGroup[(roundNo, 1)];
            var entryId = await PostAsync<EntryId>(
                "/open-entry",
                new OpenEntry(
                    this.competitionId, this.phaseOrdinal, this.roundOrdinalByRoundNo[roundNo], 1,
                    groupId, this.competitorByPilotNo[pilotNo]));

            this.entryIdBySlot[(roundNo, 1, pilotNo)] = entryId;

            if (flightSeconds is { } seconds)
            {
                await PostAsync<EntryId>("/open-flight", new OpenFlight(entryId));
                await PostAsync<EntryId>(
                    "/capture-measurement",
                    new CaptureMeasurement(entryId, 1, "flightTime", MeasuredValue.Of(seconds)));
                await PostAsync<EntryId>(
                    "/capture-measurement",
                    new CaptureMeasurement(entryId, 1, "landingDistance", MeasuredValue.Of(landingValue)));
            }

            this.enteredRows.Add(new EnteredRow(
                pilotNo, pilotName, roundNo,
                Time: isMarker ? null : timeCell,
                Landing: landing,
                Laps: table.Header.Contains("Laps") ? row["Laps"] : null,
                Height: table.Header.Contains("Height") ? row["Height"] : null,
                Penalty: table.Header.Contains("Penalty") ? row["Penalty"] : null,
                Task: null,
                SlotCells: []));
        }
    }

    // m:ss slot cells decode like the duration arm's. The fixture's schedule picks the
    // slots; Task cells never drive behaviour.
    private async Task WhenEntersSlotFamilyScores(string pilotName, long pilotNo, Table table)
    {
        string[] unionColumns =
        [
            "Round", "Task", "Time", "Landing", "Laps", "Height", "Penalty",
            "Slot 1", "Slot 2", "Slot 3", "Slot 4", "Slot 5", "Slot 6", "Slot 7",
        ];

        var unknownColumns = table.Header.Where(h => !unionColumns.Contains(h)).ToList();
        unknownColumns.Should().BeEmpty(
            $"unknown column(s) [{string.Join(", ", unknownColumns)}] — the slot-table union column set is [{string.Join(", ", unionColumns)}]");

        table.Header.Should().Contain("Task",
            "the Task column is live for slot tables — the per-round task schedule prescribes what each round reads");

        this.enteredTableColumns.UnionWith(table.Header);
        this.slotFamilyTables = true;

        string? SlotCell(DataTableRow row, int i) =>
            table.Header.Contains($"Slot {i + 1}") ? row[$"Slot {i + 1}"] : null;

        foreach (var row in table.Rows)
        {
            var roundNo = int.Parse(row["Round"], CultureInfo.InvariantCulture);

            this.taskCodeByRoundNo.TryGetValue(roundNo, out var taskCode).Should().BeTrue(
                $"round {roundNo} has no drawn task round — a slot table can only enter prescribed rounds");

            if (!ReplayDriver.F3KSlotMap.TryGetValue(taskCode!, out var slots))
            {
                throw new NotSupportedException(
                    $"Fixture '{this.fixture.Slug}': round {roundNo} names GS task '{taskCode}', which is not in "
                    + "the F3K slot-column capture map — widen F3KSlotMap with its CalcRawScoreF3K semantics first.");
            }

            var captures = new List<decimal>();
            var unflown = false;

            foreach (var i in Enumerable.Range(0, 7))
            {
                var header = $"Slot {i + 1}";
                var cell = SlotCell(row, i);

                if (cell is null || cell == "—")
                {
                    continue;
                }

                var mmss = MmssPattern.Match(cell);

                if (mmss.Success)
                {
                    (i < slots.Count).Should().BeTrue(
                        $"round {roundNo}, {pilotName}: {header} cell '{cell}' names a slot task '{taskCode}' does not read (it reads {slots.Count} slot(s)) — such cells must be '—'");

                    captures.Add(ParseMmss(cell));
                    continue;
                }

                (cell == MarkerNoFlight || cell == MarkerZeroUnrecorded).Should().BeTrue(
                    $"round {roundNo}, {pilotName}: {header} cell '{cell}' is neither '—', m:ss, '{MarkerNoFlight}' nor '{MarkerZeroUnrecorded}'");

                (i == 0 && !unflown).Should().BeTrue(
                    $"round {roundNo}, {pilotName}: marker '{cell}' is only legal in Slot 1 of an unflown row");

                unflown = true;
            }

            if (unflown)
            {
                captures.Should().BeEmpty(
                    $"round {roundNo}, {pilotName}: a '{MarkerNoFlight}'/'{MarkerZeroUnrecorded}' row must carry no flight slot values");
            }

            var groupId = this.groupIdByRoundAndGroup[(roundNo, 1)];
            var entryId = await PostAsync<EntryId>(
                "/open-entry",
                new OpenEntry(
                    this.competitionId, this.phaseOrdinal, this.roundOrdinalByRoundNo[roundNo], 1,
                    groupId, this.competitorByPilotNo[pilotNo]));

            this.entryIdBySlot[(roundNo, 1, pilotNo)] = entryId;

            // One POST per occurrence row, naming that row's task-round: PerOccurrence
            // accrual multiplies the points per row.
            var penaltyCell = table.Header.Contains("Penalty") ? row["Penalty"] : null;

            if (penaltyCell is not null && penaltyCell != "—")
            {
                var parsed = int.TryParse(penaltyCell, NumberStyles.Integer, CultureInfo.InvariantCulture, out var penalty)
                             && penalty > 0;

                parsed.Should().BeTrue(
                    $"round {roundNo}, {pilotName}: Penalty cell '{penaltyCell}' is neither '—' nor a positive integer");

                await PostAsync<CompetitionId>(
                    "/record-competition-penalty",
                    new RecordCompetitionPenalty(
                        this.competitionId, ReplayDriver.CompetitionPenaltyInfractionType, PenaltyScope.Competition,
                        this.competitorByPilotNo[pilotNo],
                        new TaskRoundCoordinate(this.phaseOrdinal, this.roundOrdinalByRoundNo[roundNo], 1), By: CdName));
            }

            foreach (var i in Enumerable.Range(0, captures.Count))
            {
                await PostAsync<EntryId>("/open-flight", new OpenFlight(entryId));
                await PostAsync<EntryId>(
                    "/capture-measurement",
                    new CaptureMeasurement(entryId, i + 1, "flightTime", MeasuredValue.Of(captures[i])));
            }

            this.enteredRows.Add(new EnteredRow(
                pilotNo, pilotName, roundNo,
                Time: null,
                Landing: table.Header.Contains("Landing") ? row["Landing"] : null,
                Laps: table.Header.Contains("Laps") ? row["Laps"] : null,
                Height: table.Header.Contains("Height") ? row["Height"] : null,
                Penalty: penaltyCell,
                Task: row["Task"],
                SlotCells: [.. Enumerable.Range(0, 7).Select(i => SlotCell(row, i))]));
        }
    }

    // ------------------------------------------------------------------ Then

    [Then("^the entered tables match the fixture's scores-raw exactly, cell for cell$")]
    public void ThenTheEnteredTablesMatchTheFixtureScoresRawExactlyCellForCell()
    {
        // Tables are diffed against scores-raw cell for cell, collecting every mismatch, so an
        // authoring error never looks like a comparator failure.
        var mismatches = new List<string>();
        var rows = this.fixture.ScoresRaw.Rows;

        var enteredKeys = this.enteredRows.Select(r => (r.RoundNo, r.PilotNo)).ToHashSet();
        var fixtureKeys = rows.Select(r => (r.RoundNo, r.PilotNo)).ToHashSet();

        foreach (var entered in this.enteredRows.Where(e => !fixtureKeys.Contains((e.RoundNo, e.PilotNo))))
        {
            mismatches.Add(
                $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered a row but the fixture has none");
        }

        foreach (var fixtureRow in rows.Where(f => !enteredKeys.Contains((f.RoundNo, f.PilotNo))))
        {
            mismatches.Add(
                $"scores-raw mismatch — round {fixtureRow.RoundNo}, {PilotName(fixtureRow.PilotNo)}: no row entered but the fixture has one");
        }

        if (this.slotFamilyTables)
        {
            // Slot family only: the duration checks would fire on its real slot values.
            SlotArmSelfCheck(rows, mismatches);
        }
        else
        {
            foreach (var entered in this.enteredRows.Where(e => fixtureKeys.Contains((e.RoundNo, e.PilotNo))))
            {
                var fixtureRow = rows.Single(f => f.RoundNo == entered.RoundNo && f.PilotNo == entered.PilotNo);

                // Flown ⇔ marker: a fixture row is unflown iff Time1Mins <= 0 (the
                // CaptureDurationInputs rule) — a discrepancy is named both ways.
                var fixtureFlown = fixtureRow.Time1Mins > 0m;
                var enteredFlown = entered.Time is not null;

                if (fixtureFlown != enteredFlown)
                {
                    mismatches.Add(fixtureFlown
                        ? $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered 'no flight' but fixture says Time1Mins {fixtureRow.Time1Mins} (a flight)"
                        : $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Time '{entered.Time}' but fixture says Time1Mins {fixtureRow.Time1Mins} (no flight)");
                    continue;
                }

                if (!enteredFlown)
                {
                    if (entered.Landing != "—")
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Landing '{entered.Landing ?? "<none>"}' but fixture says '—' (no flight, fixture Landing is 0)");
                    }

                    continue;
                }

                // Flown rows: authored seconds == the packed-mmss decode, and the
                // authored Landing == the fixture value exactly (invariant decimal).
                var decodedSeconds = ReplayDriver.DecodePackedMinutesSeconds(fixtureRow.Time1Mins);
                var authoredSeconds = ParseMmss(entered.Time!);

                if (authoredSeconds != decodedSeconds)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Time '{entered.Time}' but fixture says '{FormatMmss(decodedSeconds)}'");
                }

                if (!decimal.TryParse(
                        entered.Landing, NumberStyles.Number, CultureInfo.InvariantCulture, out var authoredLanding))
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Landing '{entered.Landing ?? "<none>"}' but fixture says '{fixtureRow.Landing}'");
                }
                else if (authoredLanding != fixtureRow.Landing)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Landing '{entered.Landing}' but fixture says '{fixtureRow.Landing}'");
                }
            }

            // Raw columns no table can express (or omits) must be zero, else a named mismatch.
            foreach (var fixtureRow in rows)
            {
                void Neutral(decimal value, string column)
                {
                    if (value != 0m)
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {fixtureRow.RoundNo}, {PilotName(fixtureRow.PilotNo)}: fixture carries {column} {value} but the tables have no {column} column");
                    }
                }

                if (!this.enteredTableColumns.Contains("Laps"))
                {
                    Neutral(fixtureRow.Laps, "Laps");
                }

                if (!this.enteredTableColumns.Contains("Height"))
                {
                    Neutral(fixtureRow.FlightScoreDeduction, "FlightScoreDeduction");
                }

                if (!this.enteredTableColumns.Contains("Penalty"))
                {
                    Neutral(fixtureRow.Penalty, "Penalty");
                }

                Neutral(fixtureRow.Time1Secs, "Time1Secs");
                Neutral(fixtureRow.Time2Mins, "Time2Mins");
                Neutral(fixtureRow.Time2Secs, "Time2Secs");
            }
        }

        mismatches.Should().BeEmpty(
            "the hand-authored tables must reproduce scores-raw.json cell for cell — authoring errors surface HERE, never as comparator failures (story decision 3)"
            + $"{Environment.NewLine}{string.Join(Environment.NewLine, mismatches)}");
    }

    // Slot self-check: cells are diffed through the fixture's schedule and slot map. A row is
    // flown iff it has m:ss cells; an unmarked unflown row must be all '—'.
    private void SlotArmSelfCheck(ScoresRow[] rows, List<string> mismatches)
    {
        var schedule = ReplayDriver.TaskByRound(this.fixture);

        foreach (var entered in this.enteredRows.Where(e => rows.Any(f => f.RoundNo == e.RoundNo && f.PilotNo == e.PilotNo)))
        {
            var fixtureRow = rows.Single(f => f.RoundNo == entered.RoundNo && f.PilotNo == entered.PilotNo);

            if (entered.SlotCells.Count != 7)
            {
                mismatches.Add(
                    $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: the row was entered with {entered.SlotCells.Count} slot cells — a slot-family scenario's tables must all carry Slot 1..Slot 7");
                continue;
            }

            // Task cell: authored == the fixture schedule's code for the round —
            // a wrong Task cell surfaces only here.
            if (!schedule.TryGetValue(entered.RoundNo, out var taskCode))
            {
                mismatches.Add(
                    $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Task '{entered.Task ?? "<none>"}' but the fixture's schedule names no task for the round");
                continue;
            }

            if (entered.Task != taskCode)
            {
                mismatches.Add(
                    $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered Task '{entered.Task ?? "<none>"}' but fixture schedule says '{taskCode}'");
            }

            if (!ReplayDriver.F3KSlotMap.TryGetValue(taskCode, out var slots))
            {
                mismatches.Add(
                    $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: fixture schedule names GS task '{taskCode}', which is not in the F3K slot-column capture map — widen F3KSlotMap with its CalcRawScoreF3K semantics first");
                continue;
            }

            var decodedSlots = slots
                .Select(column => ReplayDriver.DecodePackedMinutesSeconds(ReplayDriver.ColumnValue(fixtureRow, column)))
                .ToList();

            var marker = entered.SlotCells
                .Select((cell, index) => (cell, index))
                .FirstOrDefault(p => p.cell is MarkerNoFlight or MarkerZeroUnrecorded);

            var fixtureFlown = decodedSlots.Exists(value => value != 0m);
            var enteredFlown = entered.SlotCells.Any(cell => cell is not null && MmssPattern.IsMatch(cell));

            // A fixture row is unflown iff all its task's slots decode to 0; discrepancies are named
            // both ways.
            if (fixtureFlown != enteredFlown)
            {
                var enteredDescription = marker.cell is null ? "no flight values" : $"'{marker.cell}'";
                mismatches.Add(fixtureFlown
                    ? $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered {enteredDescription} but fixture says task '{taskCode}' slots decode non-zero ({string.Join(", ", decodedSlots.Select(FormatMmss))}) (a flight)"
                    : $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: entered flight values ({string.Join(", ", entered.SlotCells.Where(cell => cell is not null && MmssPattern.IsMatch(cell)))}) but fixture says task '{taskCode}' slots all decode zero (no flight)");
                continue;
            }

            if (enteredFlown)
            {
                // Flown rows carry no markers — markers record unflown rows only.
                if (marker.cell is not null)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {marker.index + 1} marker '{marker.cell}' on a flown row — markers record unflown rows only");
                }

                foreach (var i in Enumerable.Range(0, 7))
                {
                    var cell = entered.SlotCells[i];

                    if (i == marker.index)
                    {
                        continue;
                    }

                    if (i >= slots.Count)
                    {
                        if (cell is not (null or "—"))
                        {
                            mismatches.Add(
                                $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '{cell}' names a slot task '{taskCode}' does not read (it reads {slots.Count} slot(s)) — must be '—'");
                        }

                        continue;
                    }

                    var fixtureDecoded = decodedSlots[i];
                    var fixturePacked = ReplayDriver.ColumnValue(fixtureRow, slots[i]);

                    if (cell is null or "—")
                    {
                        if (fixtureDecoded != 0m)
                        {
                            mismatches.Add(
                                $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '—' but fixture says '{FormatMmss(fixtureDecoded)}' (packed {fixturePacked})");
                        }

                        continue;
                    }

                    var mmss = MmssPattern.Match(cell);

                    if (!mmss.Success)
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '{cell}' is neither '—' nor m:ss");
                        continue;
                    }

                    if (fixtureDecoded == 0m)
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '{cell}' but fixture says '—' (packed {fixturePacked})");
                    }
                    else if (ParseMmss(cell) != fixtureDecoded)
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '{cell}' but fixture says '{FormatMmss(fixtureDecoded)}' (packed {fixturePacked})");
                    }
                }
            }
            else
            {
                // 'no flight' is valid only on task code 'X'; 'zero (unrecorded)' only on an unflown
                // row of another task. A marker on the wrong arm is a mismatch.
                if (marker.cell is not null)
                {
                    var markerOnRightArm = marker.cell == MarkerNoFlight
                        ? taskCode == "X"
                        : taskCode != "X";

                    if (!markerOnRightArm)
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: marker '{marker.cell}' on task '{taskCode}' — '{MarkerNoFlight}' is valid only on 'X' rows, '{MarkerZeroUnrecorded}' only on unflown non-'X' rows");
                    }
                }

                // Unflown rows record no flights: every slot cell beyond the
                // marker must be '—' (markerless unflown rows included).
                foreach (var i in Enumerable.Range(0, 7))
                {
                    if (i == marker.index)
                    {
                        continue;
                    }

                    if (entered.SlotCells[i] is not (null or "—"))
                    {
                        mismatches.Add(
                            $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Slot {i + 1} cell '{entered.SlotCells[i]}' on an unflown row must be '—'");
                    }
                }
            }

            // Penalty: authored '—' ⇔ 0, integer otherwise, and it must equal
            // the fixture row's Penalty exactly.
            if (entered.Penalty is null or "—")
            {
                if (fixtureRow.Penalty != 0)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Penalty cell '—' but fixture says {fixtureRow.Penalty}");
                }
            }
            else if (int.TryParse(entered.Penalty, NumberStyles.Integer, CultureInfo.InvariantCulture, out var authoredPenalty))
            {
                if (authoredPenalty != fixtureRow.Penalty)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Penalty cell '{entered.Penalty}' but fixture says {fixtureRow.Penalty}");
                }
            }
            else
            {
                mismatches.Add(
                    $"scores-raw mismatch — round {entered.RoundNo}, {entered.PilotName}: Penalty cell '{entered.Penalty}' is neither '—' nor an integer");
            }
        }

        // Every column no task in the schedule maps must be all zero in scores-raw.
        var mappedColumns = new HashSet<string>();

        foreach (var code in schedule.Values)
        {
            if (ReplayDriver.F3KSlotMap.TryGetValue(code, out var slotList))
            {
                foreach (var column in slotList)
                {
                    mappedColumns.Add(column);
                }
            }
        }

        foreach (var column in RawSlotColumns.Where(c => !mappedColumns.Contains(c)))
        {
            foreach (var fixtureRow in rows)
            {
                var value = ReplayDriver.ColumnValue(fixtureRow, column);

                if (value != 0m)
                {
                    mismatches.Add(
                        $"scores-raw mismatch — round {fixtureRow.RoundNo}, {PilotName(fixtureRow.PilotNo)}: fixture carries {column} {value} but no task in the fixture's schedule maps {column}");
                }
            }
        }
    }

    [Then(@"^round (\d+) is completed and scored$")]
    public async Task ThenRoundIsCompletedAndScored(int roundNo)
    {
        roundNo.Should().BeLessThanOrEqualTo(this.roundOrdinalByRoundNo.Count,
            "only a prescribed round can be completed");

        // "Scored" is narrative — scoring is a read model; nothing to POST.
        await PostAsync<CompetitionId>(
            "/complete-task-round",
            new CompleteTaskRound(this.competitionId, this.phaseOrdinal, RoundOrdinal: roundNo, 1));
    }

    [Then("^the competition is finalised$")]
    public async Task ThenTheCompetitionIsFinalised()
    {
        await PostAsync<CompetitionId>("/finalise-competition", new FinaliseCompetition(this.competitionId, CdName));

        // The ReplayOutcome for the comparison step, keyed and accumulated as ReplayDriver does.
        var taskNo = this.fixture.ScoresRaw.Rows.Select(r => r.TaskNo).Distinct().Single();

        this.outcome = new ReplayOutcome(
            CompetitionId: this.competitionId,
            PhaseOrdinal: this.phaseOrdinal,
            TaskRounds:
            [
                .. this.roundOrdinalByRoundNo.OrderBy(kv => kv.Key)
                    .Select(kv => new ReplayTaskRound(taskNo, kv.Key, this.taskCodeByRoundNo[kv.Key], kv.Value, 1)),
            ],
            GroupIdByGroup: this.groupIdByRoundAndGroup.ToDictionary(
                kv => new ReplayGroupKey(taskNo, kv.Key.RoundNo, kv.Key.GroupNo, 0), kv => kv.Value),
            EntryIdBySlot: this.entryIdBySlot.ToDictionary(
                kv => new ReplaySlotKey(taskNo, kv.Key.RoundNo, kv.Key.GroupNo, 0, kv.Key.PilotNo), kv => kv.Value),
            CompetitorByPilotNo: this.competitorByPilotNo,
            CommandsIssued: this.commandsIssued,
            DefinitionContentHash: this.contentHash);

        this.outcome.CompetitionId.Should().Be(this.competitionId,
            "the referee's outcome must name the competition this scenario just finalised");
    }

    /// <summary>
    /// The literal placings. Dropped is checked cell by cell: where every dropped candidate
    /// is zero, conservation alone cannot catch a wrong-round drop.
    /// </summary>
    [Then("^the final placings are$")]
    public async Task ThenTheFinalPlacingsAre(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var finalScores = await ApiClient.GetAsync<CompetitionScoreView>(
            AcceptanceFixture.Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var conservationRows = await Comparator.ConservationByCompetitor(
            this.outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);
        var conservationByCompetitor = conservationRows.ToDictionary(r => r.Competitor);

        // Name → PilotNo → CompetitorId. The full universe must be covered so
        // the tie-group checks below are complete.
        var competitorByName = this.pilotNameByNo.ToDictionary(kv => kv.Value, kv => this.competitorByPilotNo[kv.Key]);

        table.Rows.Should().HaveCount(this.competitorByPilotNo.Count,
            "the literal placings table must cover the full competitor universe, or the tie-group checks are incomplete");

        var names = table.Rows.Select(r => r["Name"]).ToList();
        names.Should().OnlyHaveUniqueItems("duplicate names would make the tie-group checks ambiguous");

        var tableNamesByPlace = new Dictionary<int, List<string>>();

        foreach (var row in table.Rows)
        {
            var name = row["Name"];

            competitorByName.TryGetValue(name, out var competitorId).Should().BeTrue(
                $"unknown placings-table name '{name}' — the fixture's pilots are [{string.Join(", ", competitorByName.Keys.Order())}]");

            var place = int.Parse(row["Place"].TrimStart('='), CultureInfo.InvariantCulture);

            if (!tableNamesByPlace.TryGetValue(place, out var atPlace))
            {
                tableNamesByPlace[place] = atPlace = [];
            }

            atPlace.Add(name);

            var conservationRow = conservationByCompetitor.GetValueOrDefault(competitorId);
            conservationRow.Should().NotBeNull(
                $"{name} must carry a conservation row — every competitor in the universe is scored");

            var expectedDroppedCell = conservationRow.DroppedRoundOrdinals.Count == 0
                ? "—"
                : "Rnd" + string.Join(", ", conservationRow.DroppedRoundOrdinals);

            row["Dropped"].Should().Be(expectedDroppedCell,
                $"{name}: the Dropped cell must be the engine's own dropped rounds "
                + $"(engine dropped [{string.Join(", ", conservationRow.DroppedRoundOrdinals)}]) — conservation "
                + "alone cannot catch a wrong-round zero drop");
        }

        var scoreByCompetitor = finalScores.Scores.ToDictionary(s => s.CompetitorRef);
        var pilotNoByCompetitor = this.competitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var hasPenaltyColumn = table.Header.Contains("Penalty");

        string CompetitorName(CompetitorId competitorId) =>
            pilotNoByCompetitor.TryGetValue(competitorId, out var pilotNo) ? PilotName(pilotNo) : competitorId.ToString();

        foreach (var row in table.Rows)
        {
            var competitorId = competitorByName[row["Name"]];
            var final = scoreByCompetitor[competitorId];
            var place = int.Parse(row["Place"].TrimStart('='), CultureInfo.InvariantCulture);

            final.Placing.Should().Be(place,
                $"{row["Name"]}: the engine's placing must match the literal table");
            final.Score.Should().Be(decimal.Parse(row["Score"], CultureInfo.InvariantCulture),
                $"{row["Name"]}: the engine's final score must match the literal table EXACTLY");

            if (!hasPenaltyColumn)
            {
                continue;
            }

            int.TryParse(row["Penalty"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var penalty).Should()
                .BeTrue($"{row["Name"]}: Penalty cell '{row["Penalty"]}' must be an invariant integer");

            conservationByCompetitor[competitorId].PenaltyDeduction.Should().Be(penalty,
                $"{row["Name"]}: the engine's aggregate-penalty deduction must match the literal Penalty cell");

            penalty.Should().Be(
                this.fixture.ScoresRaw.Rows.Where(r => r.PilotNo == pilotNoByCompetitor[competitorId]).Sum(r => r.Penalty),
                $"{row["Name"]}: the literal Penalty cell must equal the fixture's Σ Penalty for the pilot");
        }

        // Tie integrity: the names the table shows at each place must be
        // exactly the competitors the engine places there.
        var engineNamesByPlace = finalScores.Scores
            .Where(s => s.Placing.HasValue)
            .GroupBy(s => s.Placing!.Value)
            .ToDictionary(g => g.Key, g => g.Select(s => CompetitorName(s.CompetitorRef)).ToHashSet());

        foreach (var (place, tableNames) in tableNamesByPlace)
        {
            var engineNames = engineNamesByPlace.GetValueOrDefault(place, []);

            tableNames.ToHashSet().SetEquals(engineNames).Should().BeTrue(
                $"place {place}: the tie group must contain exactly the competitors the engine places there — "
                + $"table [{string.Join(", ", tableNames)}] vs engine [{string.Join(", ", engineNames.Order())}]");
        }

        // Conservation: the per-round post-normalisation cells (the view's RawScore), less the
        // dropped cells and penalties, equal the final Score exactly.
        foreach (var competitorId in this.competitorByPilotNo.Values)
        {
            var name = CompetitorName(competitorId);
            var conservationRow = conservationByCompetitor.GetValueOrDefault(competitorId);
            conservationRow.Should().NotBeNull(
                $"{name} must carry a conservation row — the competitor must appear in the scored task-rounds");

            (conservationRow.CellSum - conservationRow.DroppedSum - conservationRow.PenaltyDeduction)
                .Should().Be(conservationRow.FinalScore,
                $"{name}: Σ cells {conservationRow.CellSum} − dropped {conservationRow.DroppedSum} − penalties "
                + $"{conservationRow.PenaltyDeduction} must equal the engine's final Score exactly");
        }
    }

    [Then("^the three-grain oracle comparison over the same competition still runs exact$")]
    public async Task ThenTheThreeGrainOracleComparisonOverTheSameCompetitionStillRunsExact()
    {
        // The JSON harness stays the referee: the same three-grain comparison over this competition.
        var report = await Comparator.CompareAsync(
            this.fixture, this.outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        report.AllGrainsExact.Should().BeTrue(
            "the literal record must reproduce the same competition the JSON harness proves exact"
            + $"{Environment.NewLine}{report.DiffTable()}");

        report.Conserves.Should().BeTrue(
            "score conservation must hold for every competitor"
            + $"{Environment.NewLine}{report.ConservationTable()}");

        // The referee may excuse exactly the committed ledger: every entry excuses a real
        // divergence (T1 its documentary non-run), none is missing and none is extra.
        var committed = this.fixture.Divergences;
        var triage = this.fixture.Competition.Triage;
        var violations = new List<string>();

        foreach (var i in Enumerable.Range(0, committed.Count))
        {
            var entry = committed[i];
            // A ledger entry that omits "reason" deserialises null into the
            // non-nullable property, so the fallback is real.
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            var excerpt = entry.Reason is { } reasonText && reasonText.Length > 60
                ? reasonText[..60] + "…"
                : entry.Reason ?? "";
            var named = $"entry {i} (grain '{entry.Grain}', reason '{excerpt}')";

            if (string.IsNullOrWhiteSpace(entry.Grain))
            {
                violations.Add(
                    $"{named}: expected a non-empty grain SubtractLedger can match, found '{entry.Grain}'");
            }

            var pilotFormed = entry.PilotNo is not { } pilot
                || pilot.ValueKind == JsonValueKind.Number && pilot.TryGetInt64(out _)
                || pilot.ValueKind == JsonValueKind.String && pilot.GetString() == "*";

            if (!pilotFormed)
            {
                violations.Add(
                    $"{named}: expected PilotNo to be a pilot number or \"*\" (SubtractLedger's Covers), "
                    + $"found {entry.PilotNo?.GetRawText() ?? "null"}");
            }

            // Every committed entry declares a known kind: T1 an unrun team comparison, R1 a
            // representation divergence whose numeric values are both pinned.
            string? kind = null;

            try
            {
                kind = entry.KindNormalized;
            }
            catch (InvalidOperationException ex)
            {
                violations.Add($"{named}: {ex.Message}");
            }

            if (kind is "numeric")
            {
                try
                {
                    entry.RequirePins();
                }
                catch (InvalidOperationException ex)
                {
                    violations.Add($"{named}: {ex.Message}");
                }
            }

            if (string.IsNullOrWhiteSpace(entry.Reason))
            {
                violations.Add(
                    $"{named}: expected a triage-cited reason (an entry lands only after human triage), found none");
            }
            else
            {
                if (!TriageCitationPattern.IsMatch(entry.Reason))
                {
                    violations.Add(
                        $"{named}: expected the reason to cite a triage decision (D1..D6 / trap 3 / R1 / T1), found '{entry.Reason}'");
                }

                var t1Cited = T1CitationPattern.IsMatch(entry.Reason);

                if (t1Cited && kind is not (null or "unsupportedComparison"))
                {
                    violations.Add(
                        $"{named}: a T1-cited entry discloses an unrun team comparison without witnessing "
                        + "numeric equality or a computed mismatch — expected kind 'unsupportedComparison', "
                        + $"found '{kind}'");
                }

                var r1Cited = R1CitationPattern.IsMatch(entry.Reason);

                if (r1Cited && kind is not (null or "numeric"))
                {
                    violations.Add(
                        $"{named}: an R1-cited entry is a representation divergence with pinned values — "
                        + $"expected kind 'numeric', found '{kind}'");
                }

                if (t1Cited)
                {
                    if (triage?.UseTeams != true)
                    {
                        violations.Add(
                            $"{named}: expected the fixture's triage block to declare UseTeams=true for a T1-cited entry, "
                            + $"found {(triage is null ? "no triage block" : triage.UseTeams?.ToString() ?? "null")}");
                    }

                    if (triage?.NbrForTeamScore is not { } declaredTeam)
                    {
                        violations.Add(
                            $"{named}: expected the fixture's triage block to declare NbrForTeamScore for a T1-cited entry, found none");
                    }
                    else
                    {
                        if (!entry.Reason.Contains("teams-mvp.md", StringComparison.OrdinalIgnoreCase)
                            || !entry.Reason.Contains("decision 8", StringComparison.OrdinalIgnoreCase))
                        {
                            violations.Add(
                                $"{named}: expected the T1 reason to cite teams-mvp.md owner decision 8, found '{entry.Reason}'");
                        }

                        if (!entry.Reason.Contains($"NbrForTeamScore={declaredTeam}", StringComparison.OrdinalIgnoreCase))
                        {
                            violations.Add(
                                $"{named}: expected the T1 reason to name the declared NbrForTeamScore={declaredTeam}, found '{entry.Reason}'");
                        }

                        if (report.TeamsCompared != 0)
                        {
                            violations.Add(
                                $"{named}: expected the team grain not to have run (T1: the declared method is never emulated), "
                                + $"found {report.TeamsCompared} standing(s) compared");
                        }
                    }
                }
            }
        }

        violations.AddRange(committed
            .GroupBy(entry => (
                Grain: entry.Grain.Trim().ToLowerInvariant(),
                entry.Round,
                entry.Group,
                Pilot: IdentityPilotNo(entry)))
            .Where(group => group.Count() > 1)
            .Select(group =>
                $"grain '{group.Key.Grain}' (round {group.Key.Round?.ToString(CultureInfo.InvariantCulture) ?? "any"}, "
                + $"group {group.Key.Group?.ToString(CultureInfo.InvariantCulture) ?? "any"}, pilot {group.Key.Pilot}): "
                + $"expected one committed entry per SubtractLedger identity, found {group.Count()}"));

        if (triage?.UseTeams == true && triage.NbrForTeamScore is { } declaredMethod && declaredMethod != 3)
        {
            var t1Count = committed
                .Count(entry => entry.Reason is { } citedReason
                    && T1CitationPattern.IsMatch(citedReason));

            if (t1Count != 1)
            {
                violations.Add(
                    "expected exactly one documentary T1 entry excusing the declared team method "
                    + $"(UseTeams=true, NbrForTeamScore={declaredMethod} — the grain does not run; "
                    + $"teams-mvp.md owner decision 8), found {t1Count}");
            }
        }

        if (committed.Count > 0)
        {
            var unledgeredFixture = this.fixture with { Divergences = [] };
            var unledgeredReport = await Comparator.CompareAsync(
                unledgeredFixture, this.outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);
            var unledgeredMismatches = unledgeredReport.RawMismatches
                .Concat(unledgeredReport.NormalisedMismatches)
                .Concat(unledgeredReport.RankingMismatches)
                .ToList();

            foreach (var entry in committed)
            {
                if (entry.Reason is { } citedReason
                    && T1CitationPattern.IsMatch(citedReason))
                {
                    continue;
                }

                // The excuse is the entry's typed witness, so a moved cell or altered value no longer
                // satisfies it.
                var excusedCount = unledgeredMismatches.Count(mismatch =>
                    Comparator.LedgerWitnesses(entry, mismatch));

                if (excusedCount == 0)
                {
                    violations.Add(
                        $"grain '{entry.Grain}' (round {entry.Round?.ToString(CultureInfo.InvariantCulture) ?? "any"}, "
                        + $"group {entry.Group?.ToString(CultureInfo.InvariantCulture) ?? "any"}, pilot {IdentityPilotNo(entry)}): "
                        + "expected the committed entry to excuse a real divergence of the unledgered run "
                        + $"({unledgeredMismatches.Count} mismatch(es) carried), found none — "
                        + "an extra divergence beyond the excused set");
                }
            }
        }

        violations.Should().BeEmpty(
            "the referee may be excused exactly the committed ledger — no extra divergence beyond the committed entries, none missing:"
            + $"{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    // ----------------------------------------------------------------- helpers

    private string PilotName(long pilotNo) => this.pilotNameByNo.GetValueOrDefault(pilotNo, $"pilot {pilotNo}");

    // A ledger entry's SubtractLedger identity for the excused-set comparison; pilot is a number or "*".
    private static string IdentityPilotNo(DivergenceEntry entry)
    {
        if (entry.PilotNo is not { } pilot)
        {
            return "any";
        }

        if (pilot.ValueKind == JsonValueKind.Number && pilot.TryGetInt64(out var number))
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        return pilot.ValueKind == JsonValueKind.String ? pilot.GetString() ?? "any" : pilot.GetRawText();
    }

    private static decimal ParseMmss(string cell)
    {
        var match = MmssPattern.Match(cell);

        return decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 60m
               + decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
    }

    private static string FormatMmss(decimal seconds)
    {
        var minutes = Math.Truncate(seconds / 60m);

        return $"{minutes}:{seconds - minutes * 60m:00}";
    }

    private async Task<T> PostAsync<T>(string path, object command)
    {
        this.commandsIssued++;

        return await ApiClient.PostCommandAsync<T>(AcceptanceFixture.Client, path, command);
    }
}

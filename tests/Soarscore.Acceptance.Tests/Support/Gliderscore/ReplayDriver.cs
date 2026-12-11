// Replays one fixture through the public command surface only, from class publication to finalise.
// Draw, capture and penalties come from GliderScore's rows; parallel-run mode swaps in a seed class.

using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>One replayed group, keyed by GliderScore TaskNo, RoundNo, GroupNo and ReFlightNo
/// (above 0 for a same-round re-flight group).</summary>
public readonly record struct ReplayGroupKey(int TaskNo, int RoundNo, int GroupNo, int ReFlightNo);

/// <summary>
/// One replayed slot: a <see cref="ReplayGroupKey"/> plus the pilot — exactly
/// the oracle's "{TaskNo}/{RoundNo}/{GroupNo}/{ReFlightNo}/{PilotNo}" key.
/// </summary>
public readonly record struct ReplaySlotKey(int TaskNo, int RoundNo, int GroupNo, int ReFlightNo, long PilotNo);

/// <summary>
/// One replayed task-round: where the engine holds the (GliderScore task, round)
/// pair, and the task code the engine drew for it.
/// </summary>
public sealed record ReplayTaskRound(int TaskNo, int RoundNo, string TaskCode, int RoundOrdinal, int TaskRoundOrdinal);

/// <summary>Everything the comparator needs. CommandsIssued is a pure function of the fixture,
/// so two replays must agree or state bled through the shared store.</summary>
public sealed record ReplayOutcome(
    CompetitionId CompetitionId,
    int PhaseOrdinal,
    IReadOnlyList<ReplayTaskRound> TaskRounds,
    IReadOnlyDictionary<ReplayGroupKey, GroupId> GroupIdByGroup,
    IReadOnlyDictionary<ReplaySlotKey, EntryId> EntryIdBySlot,
    IReadOnlyDictionary<long, CompetitorId> CompetitorByPilotNo,
    int CommandsIssued,
    // The published definition's content hash, proving adoption accepted it.
    string? DefinitionContentHash = null,
    // Parameters bound from the comp's config in parallel-run mode (name to value); null in parity mode.
    IReadOnlyDictionary<string, decimal>? ParallelRunBindings = null)
{
    /// <summary>Round ordinal by fixture RoundNo (a round holds one ordinal whatever its tasks).</summary>
    public IReadOnlyDictionary<int, int> RoundOrdinalByRoundNo =>
        TaskRounds.GroupBy(t => t.RoundNo).ToDictionary(g => g.Key, g => g.First().RoundOrdinal);
}

/// <summary>Replays the fixture under a seed class (as loaded, never a copy), binding parameters
/// from the comp's config and gating capture on its metrics. Omit for the parity replay.</summary>
public sealed record ParallelRunMode(ClassDefinition SeedDefinition);

/// <summary>The registry's per-fixture replay declarations; an in-memory self-test fixture
/// with no registry entry supplies its own.</summary>
public sealed record ReplayScope(
    IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> PrescriptionOnly,
    IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> FlightLess,
    IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)> SameRoundReflights)
{
    public static ReplayScope FromRegistry(string slug) => new(
        CorpusReplayRegistry.PrescriptionOnlySlots().GetValueOrDefault(slug) ?? [],
        CorpusReplayRegistry.FlightLessSlots().GetValueOrDefault(slug) ?? [],
        CorpusReplayRegistry.SameRoundReflights().GetValueOrDefault(slug) ?? []);
}

public sealed class ReplayDriver(HttpClient client)
{
    private const string CdName = "Gliderscore replay harness";

    // One command POST is one count, behind ReplayOutcome.CommandsIssued; GETs are not counted.
    private int commandsIssued;

    // Round-scoped parameter binds by fixture slug, from corpus-registry.json: oracle-reconciled values
    // the fixture's input files do not carry. Each binds before any entry opens.
    private static IReadOnlyDictionary<string, IReadOnlyList<(string Parameter, int RoundNo, decimal Value)>>
        RoundParameterBindings => CorpusReplayRegistry.RoundParameterBinds();

    // Per-fixture slots to prescribe with no scores-raw row (every competitor must appear every round),
    // parallel-run scored windows and landing tapes, all from corpus-registry.json with a basisRef.
    private static IReadOnlyDictionary<string, int> ParallelRunScoredWindowRounds =>
        CorpusReplayRegistry.ScoredWindowRounds();

    private static IReadOnlyDictionary<string, (string Instrument, string TapeFileName)> ParallelRunLandingTapes =>
        CorpusReplayRegistry.LandingTapes();

    // Parallel-run pairs that neither refuse nor apply the parity round binds, per corpus-registry.json.
    private static IReadOnlySet<string> ParallelRunSkipParityRoundBinds =>
        CorpusReplayRegistry.SkipParityRoundBinds();

    /// <summary>Binds the seed's parameters from the comp's actual config, never tuned to GS's numbers.
    /// A no-default parameter must be bound; targetTime takes durTargetTime; others keep defaults.</summary>
    private static List<(string Parameter, decimal Value)> DeriveParallelRunBindings(
        GliderscoreFixture fixture,
        ClassDefinition seed,
        IReadOnlyList<ScoresRow> drawnRows,
        HashSet<(int TaskNo, int RoundNo, int GroupNo, long PilotNo)> prescriptionOnly)
    {
        // The realised draw's shape, measured on entered rounds only: a snapshot window prescribes rounds
        // it never enters, and prescription-only slots never fly.
        var window = fixture.ExpectedResult.ScoredWindow;
        var inWindow = window is null
            ? drawnRows
            : [.. drawnRows.Where(r => r.RoundNo >= window.FirstRound && r.RoundNo <= window.LastRound)];
        // The smallest drawn group is the least-constraining honest groupSize:
        // the seed refuses any group below it, and the rules state no size.
        var smallestDrawnGroup = drawnRows
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .Min(g => g.Count());
        var roundsFlown = inWindow.Select(r => r.RoundNo).Distinct().Count();
        var smallestEnteredGroup = inWindow
            .Where(r => !prescriptionOnly.Contains((r.TaskNo, r.RoundNo, r.GroupNo, r.PilotNo)))
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .Min(g => g.Count());

        var binds = new List<(string Parameter, decimal Value)>();

        foreach (var parameter in seed.Parameters)
        {
            if (parameter.DefaultValue is null)
            {
                // carryPenalties binds nothing: it is a Flag the decimal bind cannot carry, and no fly-off
                // ever draws, so it is never read.
                if (parameter.Name == "carryPenalties")
                {
                    continue;
                }

                binds.Add((parameter.Name, parameter.Name switch
                {
                    "groupSize" => smallestDrawnGroup,
                    "minRounds" => roundsFlown,
                    // The smallest group that will actually fly in the scored window, so prescription validates
                    // and flown groups never fall below it.
                    "minPerGroup" => smallestEnteredGroup,
                    // NZ.7.8(ff) fixes no fly-off size; 1 is least constraining and no fly-off draws.
                    "flyoffSize" => 1m,
                    // NZ.3.12.5 l states no minimum re-flight group; no fixture here exercises it.
                    "minNewGroup" => 1m,
                    // F3J.11 states no fly-off minimum; 1 is least constraining and the fly-off never draws.
                    "flyoffMinRounds" => 1m,
                    // NZ.7.7(e)(xi) leaves the working time to the CD; it never affects a score.
                    "roundDuration" => 3600m,
                    _ => throw new NotSupportedException(
                        $"Seed class '{seed.Name}' declares no-default parameter '{parameter.Name}', which this "
                        + "harness's per-pair parameter mapping does not derive — a mapping gap "
                        + "(seed-definition-parallel-run.md WI-1 item 2), not something to guess."),
                }));
            }
            else if (parameter.BoundAt == ParameterBindingPoint.BeforeFlying && parameter.Name == "targetTime")
            {
                var dur = DurFamilyRow.Of(fixture.Competition)
                    ?? throw new InvalidOperationException(
                        $"Fixture '{fixture.Slug}': the seed's targetTime is derived from the comp's actual durTargetTime, "
                        + "but the fixture carries no Dur family row — a non-duration pair needs its own mapping.");

                binds.Add(("targetTime", dur.DurTargetTime));
            }
        }

        return binds;
    }

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Test-data seeding only: lowercases the e-mail addresses this replay freshly mints for the fixture's pilots (\"gliderscore-<slug>-pilot-<n>@example.com\"); the value flows solely into the register-person command of this same replay run, is never compared or round-tripped case-sensitively, and no security decision reads it.")]
    public async Task<ReplayOutcome> ReplayAsync(
        GliderscoreFixture fixture, ParallelRunMode? parallelRun = null, ReplayScope? scope = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        scope ??= ReplayScope.FromRegistry(fixture.Slug);

        // ------------------------------------------------------------ publish
        // Parallel-run publishes the seed definition; a seed failing adoption is reported, never worked round.
        var definition = parallelRun?.SeedDefinition ?? fixture.Definition;
        var contentHash = await PostAsync<string>(
            "/publish-class-definition", new PublishClassDefinition(definition));

        // A run slug keeps names unique in a shared store. A missing CompDate becomes 2000-01-01 (it only
        // feeds display dates). Parallel runs carry the seed class's own name and version.
        var slug = Guid.NewGuid().ToString("N");
        var compName = parallelRun is null
            ? $"{fixture.Competition.Identity.CompName} ({slug})"
            : $"{parallelRun.SeedDefinition.Name} — {parallelRun.SeedDefinition.Version} ({slug})";
        var compDate = string.IsNullOrWhiteSpace(fixture.Competition.Identity.CompDate)
            ? new DateOnly(2000, 1, 1)
            : DateOnly.Parse(
                fixture.Competition.Identity.CompDate.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);

        var competitionId = await PostAsync<CompetitionId>(
            "/create-competition",
            new CreateCompetition(
                compName,
                parallelRun is null ? "Gliderscore replay" : "Gliderscore parallel run",
                compDate,
                compDate,
                contentHash));

        // Parallel-run only: declare the fixture's NZ landing tape right after creation,
        // so the declaration precedes every capture.
        string? landingInstrument = null;

        if (parallelRun is not null && ParallelRunLandingTapes.TryGetValue(fixture.Slug, out var tapeUse))
        {
            var tape = TapeCorpus.All.First(t => t.FileName == tapeUse.TapeFileName).Tape;

            await PostAsync<CompetitionId>(
                "/declare-instruments",
                new DeclareInstruments(
                    competitionId,
                    [new DeclaredInstrument
                    {
                        Instrument = tapeUse.Instrument,
                        Metric = "landingDistance",
                        Scale = tape.ToReadingScale(),
                    }],
                    CdName));

            landingInstrument = tapeUse.Instrument;
        }

        // ----------------------------------------------------------- register
        // compPilots row order. Emails are slug-unique per run and may not hold whitespace.
        var pilotNames = fixture.Entries.Pilots.Rows.ToDictionary(p => p.PilotNo, p => $"{p.FirstName} {p.LastName}");
        var competitorByPilotNo = new Dictionary<long, CompetitorId>();

        foreach (var row in fixture.Entries.CompPilots.Rows)
        {
            var personId = await PostAsync<PersonId>(
                "/register-person",
                new RegisterPerson(
                    pilotNames.GetValueOrDefault(row.PilotNo, $"Pilot {row.PilotNo}"),
                    new ContactDetails { Email = $"gliderscore-{slug}-pilot-{row.PilotNo}@example.com".ToLowerInvariant() },
                    null));
            competitorByPilotNo[row.PilotNo] = await PostAsync<CompetitorId>(
                "/register-competitor", new RegisterCompetitor(competitionId, personId));
        }

        // ------------------------------------------------- team mapping
        // Runs before the draw: protection-group members are refused once a live phase exists.
        await MapGliderscoreTeamsAsync(fixture, competitionId, competitorByPilotNo);

        // -------------------------------------------------------------- draw
        // GS TaskNo values map to the definition's task positions in ascending order.
        var taskNosAscending = fixture.ScoresRaw.Rows.Select(r => r.TaskNo).Distinct().Order().ToList();
        var phaseDefinition = definition.Phases[0];
        var tasksPerRound = phaseDefinition.Rounds.TasksPerRound;

        if (taskNosAscending.Count != tasksPerRound)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': its scores-raw rows carry GliderScore TaskNo [{string.Join(", ", taskNosAscending)}] "
                + $"({taskNosAscending.Count} task(s)) but the published class definition flies {tasksPerRound} task(s) per round.");
        }

        var (keptRows, makeUpRows, reflightRows, dummyRows) = DeriveDrawRows(fixture);

        // Parallel-run only: drop rows outside the declared scored window, asserting it still matches.
        if (parallelRun is not null && ParallelRunScoredWindowRounds.TryGetValue(fixture.Slug, out var scoredWindow))
        {
            ApplyParallelRunScoredWindow(fixture, keptRows, scoredWindow);
        }

        // Synthetic slots join as all-zero rows, last in flying order, after derivation so the partition
        // check judges real rows only. Prescription-only slots open no entry below.
        var prescriptionOnlySlots = SyntheticSlotsOf(
            scope.PrescriptionOnly, fixture, taskNosAscending, "prescriptionOnly");
        var flightLessSlots = SyntheticSlotsOf(scope.FlightLess, fixture, taskNosAscending, "flightLess");

        foreach (var (taskNo, roundNo, groupNo, pilotNo) in prescriptionOnlySlots.Concat(flightLessSlots))
        {
            keptRows.Add(new ScoresRow(
                TaskNo: taskNo, RoundNo: roundNo, GroupNo: groupNo, ReFlightNo: 0, PilotNo: pilotNo,
                SeqNo: keptRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo).Max(r => r.SeqNo) + 1,
                Laps: 0m, Time1Mins: 0m, Time1Secs: 0m, Time2Mins: 0m, Time2Secs: 0m,
                FlightScoreDeduction: 0m, Landing: 0m, Penalty: 0, OriginalRoundNo: roundNo));
        }

        var prescriptionOnlySet = prescriptionOnlySlots.ToHashSet();

        // A round must carry every task the phase flies; a partial round is
        // never replayed.
        foreach (var roundNo in keptRows.Select(r => r.RoundNo).Distinct().Order())
        {
            foreach (var (taskNo, position) in taskNosAscending.Select((t, i) => (t, i)))
            {
                if (!keptRows.Exists(r => r.RoundNo == roundNo && r.TaskNo == taskNo))
                {
                    var taskName = tasksPerRound > 1 ? $" ('{phaseDefinition.Tasks[position].Code}')" : string.Empty;

                    throw new InvalidOperationException(
                        $"Fixture '{fixture.Slug}': round {roundNo} has no rows for GliderScore task {taskNo}{taskName} — "
                        + $"the published phase flies {tasksPerRound} task(s) per round and a partial round is never replayed.");
                }
            }
        }

        var sameRoundGroups = RequireSameRoundReflightDeclarations(
            fixture, definition, taskNosAscending, reflightRows, scope.SameRoundReflights);

        // Rounds outside the scored window stay prescribed but are never entered or completed. A window
        // narrower than the draw is asserted against the fixture's own scored rollup.
        var snapshotWindow = fixture.ExpectedResult.ScoredWindow;

        var unscoredRounds = snapshotWindow is null
            ? []
            : keptRows.Select(r => r.RoundNo)
                .Where(n => n < snapshotWindow.FirstRound || n > snapshotWindow.LastRound)
                .ToHashSet();

        if (snapshotWindow is not null && unscoredRounds.Count > 0)
        {
            AssertSnapshotWindow(fixture, snapshotWindow);
        }

        // Empty for duration-family fixtures, whose FixedSequence phases prescribe a null TaskRef.
        var taskByRoundNo = TaskByRound(fixture);

        List<PrescribedGroup> PrescribedGroupsOf(int taskNo, int roundNo) =>
            [.. keptRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .GroupBy(r => r.GroupNo)
                .OrderBy(g => g.Key)
                .Select(g => new PrescribedGroup(
                    [.. g.OrderBy(r => r.SeqNo).Select(r => competitorByPilotNo[r.PilotNo])],
                    [.. DummyRowsOf(taskNo, roundNo, g.Key).Select(r => new DummySlot(DummyLabelOf(r, dummyRows), competitorByPilotNo[r.PilotNo]))]))];

        IEnumerable<ScoresRow> DummyRowsOf(int taskNo, int roundNo, int groupNo) =>
            dummyRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo && r.GroupNo == groupNo)
                .OrderBy(r => r.SeqNo).ThenBy(r => r.PilotNo);

        // A multi-task phase prescribes one task-round per task in definition order, with no task choice.
        var prescribedRounds = keptRows
            .Select(r => r.RoundNo)
            .Distinct()
            .Order()
            .Select(roundNo => tasksPerRound > 1
                ? new PrescribedRound(
                    TaskRef: null,
                    Groups: [],
                    TaskRounds: [.. taskNosAscending.Select(taskNo => new PrescribedTaskRound(PrescribedGroupsOf(taskNo, roundNo)))])
                : new PrescribedRound(
                    TaskRef: taskByRoundNo.GetValueOrDefault(roundNo),
                    Groups: PrescribedGroupsOf(taskNosAscending[0], roundNo)))
            .ToList();

        // Bound before /prescribe-draw, which resolves no-default parameters. Unscoped, because
        // round-scoped binds are refused for non-PerRound parameters.
        IReadOnlyDictionary<string, decimal>? parallelRunBindings = null;

        if (parallelRun is not null)
        {
            var parallelBinds = DeriveParallelRunBindings(
                fixture, parallelRun.SeedDefinition, keptRows, prescriptionOnlySet);

            foreach (var (parameter, value) in parallelBinds)
            {
                await PostAsync<CompetitionId>(
                    "/bind-parameter",
                    new BindParameter(competitionId, parameter, MeasuredValue.Of(value), CdName));
            }

            parallelRunBindings = parallelBinds.ToDictionary(b => b.Parameter, b => b.Value);
        }

        await PostAsync<CompetitionId>("/prescribe-draw", new PrescribeDraw(competitionId, prescribedRounds, CdName));
        await PostAsync<CompetitionId>("/accept-draw", new AcceptDraw(competitionId));

        // Round ordinal = 1-based position in ascending RoundNo; round-scoped binds need it.
        var roundNosAscending = keptRows.Select(r => r.RoundNo).Distinct().Order().ToList();
        var roundOrdinalByRoundNo = roundNosAscending
            .Select((roundNo, index) => (roundNo, ordinal: index + 1))
            .ToDictionary(pair => pair.roundNo, pair => pair.ordinal);

        // Bind while no entry exists: a bind into a flying round is refused. Never in parallel-run mode,
        // where applying GS-reconciled values would tune the seed run to GS.
        var skipParityRoundBinds = parallelRun is not null
            && ParallelRunSkipParityRoundBinds.Contains(fixture.Slug);

        if (parallelRun is not null && RoundParameterBindings.ContainsKey(fixture.Slug) && !skipParityRoundBinds)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}' carries parity round-scoped parameter binds, which are GS-oracle knowledge "
                + "for its GS-mirrored definition. A parallel-run pair must author its own parameter mapping "
                + "(seed-definition-parallel-run.md anti-goal: seed classes are never tuned to GS).");
        }

        if (!skipParityRoundBinds && RoundParameterBindings.GetValueOrDefault(fixture.Slug) is { } binds)
        {
            foreach (var (parameter, roundNo, value) in binds)
            {
                await PostAsync<CompetitionId>(
                    "/bind-parameter",
                    new BindParameter(
                        competitionId, parameter, MeasuredValue.Of(value), CdName,
                        PhaseOrdinal: 0, RoundOrdinal: roundOrdinalByRoundNo[roundNo]));
            }
        }

        // Ordinals are read back, not assumed (Phase is 0-based, the rest 1-based). The comparator
        // is keyed by fixture coordinates, not engine ordinals.
        var view = await ApiClient.GetAsync<CompetitionView>(client, new Uri($"/competition?id={competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        var roundsAscending = phase.Rounds.OrderBy(r => r.Ordinal).ToList();

        var groupIdByGroup = new Dictionary<ReplayGroupKey, GroupId>();
        var taskRounds = new List<ReplayTaskRound>();

        foreach (var roundNo in roundNosAscending)
        {
            var round = roundsAscending[roundOrdinalByRoundNo[roundNo] - 1];
            var engineTaskRounds = round.TaskRounds.OrderBy(t => t.Ordinal).ToList();

            foreach (var position in Enumerable.Range(0, taskNosAscending.Count))
            {
                var taskNo = taskNosAscending[position];
                var taskRound = engineTaskRounds[position];
                taskRounds.Add(new ReplayTaskRound(taskNo, roundNo, taskRound.TaskRef, round.Ordinal, taskRound.Ordinal));
                var groupNosAscending = keptRows
                    .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                    .Select(r => r.GroupNo).Distinct().Order().ToList();

                foreach (var i in Enumerable.Range(0, groupNosAscending.Count))
                {
                    groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, groupNosAscending[i], 0)] =
                        taskRound.Groups.OrderBy(g => g.Ordinal).ElementAt(i).Id;
                }
            }
        }

        // --------------------------------------------------- cell universe
        // Completing a task-round closes it to new entries, so every group's entries open first.
        var entryIdBySlot = new Dictionary<ReplaySlotKey, EntryId>();

        // Gate captures on the published definition's metrics. Only recorded data is captured; the engine
        // resolves never-recorded flags through whenNotRecorded.
        var captureGateDefinition = parallelRun?.SeedDefinition ?? fixture.Definition;

        async Task FlyAndCaptureAsync(EntryId entryId, ScoresRow row)
        {
            // A placeholder row stays flight-less (NoResult, cell 0); a flown slot opens one flight per
            // non-zero slot value, and captures carry the flight sequence.
            var captures = CaptureInputs(fixture, captureGateDefinition, row, landingInstrument);

            if (captures is not null)
            {
                var flights = captures
                    .GroupBy(c => c.Flight)
                    .OrderBy(g => g.Key)
                    .ToList();

                foreach (var flight in flights)
                {
                    await PostAsync<EntryId>("/open-flight", new OpenFlight(entryId));

                    foreach (var (metric, value, _, flag, instrument) in flight)
                    {
                        await PostAsync<EntryId>(
                            "/capture-measurement",
                            new CaptureMeasurement(
                                entryId, flight.Key, metric,
                                flag is { } f ? MeasuredValue.Of(f) : MeasuredValue.Of(value),
                                instrument));
                    }
                }
            }

            // GS option 1 keeps a restart zero in the total; the row has no flight,
            // so the infraction is recorded at entry scope, where the class declares it.
            if (row.F5JMotorReStarted
                && fixture.Competition.FamilyRows.Dur?.F5JMotorRestartOption == 1
                && captureGateDefinition.Penalties.Any(p => p.InfractionType == "propellerTurningAfterRun"))
            {
                await PostAsync<EntryId>(
                    "/record-entry-penalty",
                    new RecordEntryPenalty(entryId, "propellerTurningAfterRun", PenaltyScope.Entry, null, null));
            }
        }

        foreach (var taskRound in taskRounds)
        {
            var roundNo = taskRound.RoundNo;
            var taskNo = taskRound.TaskNo;

            // Unscored rounds open no entries and are never completed, so they are absent, not zero.
            if (unscoredRounds.Contains(roundNo))
            {
                continue;
            }

            var groupNosAscending = keptRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .Select(r => r.GroupNo).Distinct().Order();

            // Pass 1: every regular slot, by group then SeqNo. Prescription-only slots are not opened.
            foreach (var groupNo in groupNosAscending)
            {
                var groupId = groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, groupNo, 0)];

                foreach (var row in keptRows
                    .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo && r.GroupNo == groupNo
                                && !prescriptionOnlySet.Contains((r.TaskNo, r.RoundNo, r.GroupNo, r.PilotNo)))
                    .OrderBy(r => r.SeqNo))
                {
                    var entryId = await PostAsync<EntryId>(
                        "/open-entry",
                        new OpenEntry(
                            competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                            groupId, competitorByPilotNo[row.PilotNo]));

                    entryIdBySlot[SlotOf(row)] = entryId;
                    await FlyAndCaptureAsync(entryId, row);
                }
            }

            // Pass 2: each same-round re-flight is one new group; members open as Entitled or Filler with no
            // counts-for round, since a live Original does not block a reflight-role open.
            foreach (var group in sameRoundGroups.Where(g => g.TaskNo == taskNo && g.RoundNo == roundNo))
            {
                var groupId = await PostAsync<GroupId>(
                    "/append-reflight-group",
                    new AppendReflightGroup(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        [.. group.Rows.Select(r => competitorByPilotNo[r.PilotNo])],
                        $"Gliderscore re-flight group (task {taskNo}, round {roundNo}, group {group.GroupNo})"));

                groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, group.GroupNo, 1)] = groupId;

                foreach (var row in group.Rows)
                {
                    var entryId = await PostAsync<EntryId>(
                        "/open-entry",
                        new OpenEntry(
                            competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                            groupId, competitorByPilotNo[row.PilotNo],
                            Role: group.EntitledPilotNos.Contains(row.PilotNo) ? ReflightRole.Entitled : ReflightRole.Filler));

                    entryIdBySlot[SlotOf(row)] = entryId;
                    await FlyAndCaptureAsync(entryId, row);
                }
            }

            // Pass 3: make-up rows, SeqNo order. A live entry blocks an Original open, so make-ups come last.
            // Fixture rounds are contiguous from 1, so GS RoundNo is the round ordinal.
            foreach (var row in makeUpRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .OrderBy(r => r.SeqNo).ThenBy(r => r.GroupNo))
            {
                var groupId = groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, row.GroupNo, 0)];
                var entryId = await PostAsync<EntryId>(
                    "/open-entry",
                    new OpenEntry(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        groupId, competitorByPilotNo[row.PilotNo],
                        Role: ReflightRole.Entitled,
                        CountsForRoundOrdinal: (int)row.OriginalRoundNo,
                        Reason: $"Gliderscore re-flight row (OriginalRoundNo={row.OriginalRoundNo})"));

                entryIdBySlot[SlotOf(row)] = entryId;
                await FlyAndCaptureAsync(entryId, row);
            }

            // Pass 4 — the task-round's dummy rows: each is flown by its pilot as the
            // group's dummy, beside the pilot's own entry, and never scored for them.
            foreach (var row in dummyRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo).OrderBy(r => r.SeqNo))
            {
                var entryId = await PostAsync<EntryId>(
                    "/open-entry",
                    new OpenEntry(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, row.GroupNo, 0)], competitorByPilotNo[row.PilotNo],
                        DummyLabel: DummyLabelOf(row, dummyRows)));

                entryIdBySlot[SlotOf(row)] = entryId;
                await FlyAndCaptureAsync(entryId, row);
            }

            await PostAsync<CompetitionId>(
                "/complete-task-round",
                new CompleteTaskRound(competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal));
        }

        // Post-sum penalties, one POST per occurrence row. The infraction is the pair's mapped one or
        // 'competitionPenalty'; a class not declaring it takes a discretionary points deduction.
        var penaltyMap = parallelRun is null
            ? new Dictionary<int, string>()
            : CorpusReplayRegistry.PenaltyInfractions().GetValueOrDefault(fixture.Slug)
                ?? new Dictionary<int, string>();
        var declaredInfractions = parallelRun?.SeedDefinition.Penalties
            .Select(p => p.InfractionType)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var row in fixture.ScoresRaw.Rows.Where(r => r.Penalty > 0))
        {
            var replayed = taskRounds.Single(t => t.TaskNo == row.TaskNo && t.RoundNo == row.RoundNo);
            var taskRoundRef = new TaskRoundCoordinate(phase.Ordinal, replayed.RoundOrdinal, replayed.TaskRoundOrdinal);

            if (declaredInfractions is null || IsDeclaredPenalty(row, penaltyMap, declaredInfractions))
            {
                await PostAsync<CompetitionId>(
                    "/record-competition-penalty",
                    new RecordCompetitionPenalty(
                        competitionId, PenaltyInfractionFor(penaltyMap, row.TaskNo), PenaltyScope.Competition,
                        competitorByPilotNo[row.PilotNo], taskRoundRef, By: CdName));
            }
            else
            {
                await PostAsync<CompetitionId>(
                    "/record-discretionary-penalty",
                    new RecordDiscretionaryPenalty(
                        competitionId, competitorByPilotNo[row.PilotNo], taskRoundRef,
                        new PenaltyEffectSpec(PenaltyEffect.DeductPoints, row.Penalty),
                        DiscretionaryPenaltyReason, By: CdName));
            }
        }

        await PostAsync<CompetitionId>("/finalise-competition", new FinaliseCompetition(competitionId, CdName));

        return new ReplayOutcome(
            CompetitionId: competitionId,
            PhaseOrdinal: phase.Ordinal,
            TaskRounds: taskRounds,
            GroupIdByGroup: groupIdByGroup,
            EntryIdBySlot: entryIdBySlot,
            CompetitorByPilotNo: competitorByPilotNo,
            CommandsIssued: this.commandsIssued,
            DefinitionContentHash: contentHash,
            ParallelRunBindings: parallelRunBindings);
    }

    /// <summary>Maps GS's one Team number to a scoring team (UseTeams) and a protection group
    /// (UseTeamProtection); team 0 maps to nothing. Classification only when NbrForTeamScore is 3.</summary>
    private async Task MapGliderscoreTeamsAsync(
        GliderscoreFixture fixture,
        CompetitionId competitionId,
        Dictionary<long, CompetitorId> competitorByPilotNo)
    {
        var triage = fixture.Competition.Triage;

        // The master switch (decision 8): UseTeams=false ⇒ neither membership.
        if (triage?.UseTeams != true)
        {
            return;
        }

        // With UseTeams false there is no team number to map, so protection never fires alone.
        var useProtection = triage.UseTeamProtection == true;

        var teamBearing = fixture.Entries.CompPilots.Rows
            .Where(r => (r.Team ?? 0) > 0)
            .OrderBy(r => r.PilotNo)
            .ToList();

        var teamIds = new Dictionary<int, ScoringTeamId>();
        var protectionGroupIds = new Dictionary<int, ProtectionGroupId>();

        foreach (var teamNo in teamBearing.Select(r => r.Team!.Value).Distinct().Order())
        {
            teamIds[teamNo] = await PostAsync<ScoringTeamId>(
                "/define-scoring-team", new DefineScoringTeam(competitionId, $"Team {teamNo}"));

            if (useProtection)
            {
                protectionGroupIds[teamNo] = await PostAsync<ProtectionGroupId>(
                    "/define-protection-group", new DefineProtectionGroup(competitionId, $"Protection {teamNo}"));
            }
        }

        foreach (var row in teamBearing)
        {
            // OmitFromTeamScore=true is the defending-champion case: drawn
            // alongside countrymen, never contributing to their team score.
            await PostAsync<CompetitionId>(
                "/assign-scoring-team-membership",
                new AssignScoringTeamMembership(
                    competitionId, competitorByPilotNo[row.PilotNo], teamIds[row.Team!.Value],
                    Contributes: !(row.OmitFromTeamScore ?? false)));

            if (useProtection)
            {
                await PostAsync<CompetitionId>(
                    "/add-protection-group-member",
                    new AddProtectionGroupMember(
                        competitionId, competitorByPilotNo[row.PilotNo], protectionGroupIds[row.Team!.Value]));
            }
        }

        // Only NbrForTeamScore == 3 is configured; any other method is ledgered, never emulated.
        if (teamIds.Count > 0 && triage.NbrForTeamScore == 3)
        {
            await PostAsync<CompetitionId>(
                "/configure-team-classification",
                new ConfigureTeamClassification(competitionId, Enabled: true, By: CdName));
        }
    }

    /// <summary>Restricts the draw to the scored window; throws unless it equals the fixture's own
    /// last Updated round, so it can never shrink silently.</summary>
    private static void ApplyParallelRunScoredWindow(
        GliderscoreFixture fixture, List<ScoresRow> keptRows, int scoredWindow)
    {
        var maxScored = fixture.ScoresRaw.Rows
            .Where(r => string.Equals(r.Updated, "True", StringComparison.OrdinalIgnoreCase))
            .Max(r => (int?)r.RoundNo) ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored-window {scoredWindow} but carries no Updated='True' "
                + "scores-raw row to witness it against — the window names a rollup the fixture never scored.");
        if (maxScored != scoredWindow)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored-window {scoredWindow} but its MAX(RoundNo where "
                + $"Updated='True') is {maxScored} — the window no longer describes the fixture's scored rollup; "
                + "re-triage, never silently shrink.");
        }

        keptRows.RemoveAll(r => r.RoundNo > scoredWindow);
    }

    /// <summary>Throws unless the declared snapshot window ends at the fixture's own last Updated
    /// round, so it can never shrink silently.</summary>
    private static void AssertSnapshotWindow(GliderscoreFixture fixture, ExpectedScoredWindow window)
    {
        var maxScored = fixture.ScoresRaw.Rows
            .Where(r => string.Equals(r.Updated, "True", StringComparison.OrdinalIgnoreCase))
            .Max(r => (int?)r.RoundNo) ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored window R{window.FirstRound}–R{window.LastRound} but carries "
                + "no Updated='True' scores-raw row to witness it against — the window names a rollup the fixture never scored.");
        if (maxScored != window.LastRound)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored window ending R{window.LastRound} but its MAX(RoundNo where "
                + $"Updated='True') is {maxScored} — the window no longer describes the fixture's scored rollup; "
                + "re-triage, never silently shrink.");
        }
    }

    /// <summary>The rows forming the realised draw. Make-ups and same-round re-flights are returned
    /// apart for later entry opening; any other re-flight shape fails loudly.</summary>
    private static (List<ScoresRow> Kept, List<ScoresRow> MakeUpRows, List<ScoresRow> SameRoundReflightRows, List<ScoresRow> DummyRows)
        DeriveDrawRows(GliderscoreFixture fixture)
    {
        var makeUpRows = new List<ScoresRow>();
        var dummyRows = new List<ScoresRow>();
        var sameRoundRows = new List<ScoresRow>();
        var rows = new List<ScoresRow>();

        foreach (var row in fixture.ScoresRaw.Rows)
        {
            if (row.ReFlightNo > 1)
            {
                throw new NotSupportedException(
                    $"Fixture '{fixture.Slug}': task {row.TaskNo} round {row.RoundNo} group {row.GroupNo} pilot {row.PilotNo} "
                    + $"carries ReFlightNo {row.ReFlightNo}; only a first re-flight (ReFlightNo 1) is modelled.");
            }

            if (row.ReFlightNo == 1)
            {
                if (row.OriginalRoundNo != row.RoundNo)
                {
                    throw new NotSupportedException(
                        $"Fixture '{fixture.Slug}': task {row.TaskNo} round {row.RoundNo} group {row.GroupNo} pilot {row.PilotNo} "
                        + $"is a re-flight row with OriginalRoundNo {row.OriginalRoundNo} ≠ RoundNo — a re-flight that counts "
                        + "for another round is a make-up row (ReFlightNo 0).");
                }

                sameRoundRows.Add(row);
            }
            else if (row.OriginalRoundNo != row.RoundNo)
            {
                makeUpRows.Add(row);
            }
            else
            {
                rows.Add(row);
            }
        }

        // A make-up whose pilot also has a regular row for that original round and task is a dummy
        // flight: GliderScore has no dummy concept and stores it against the flyer.
        dummyRows.AddRange(makeUpRows.Where(makeUp => rows.Exists(r =>
            r.PilotNo == makeUp.PilotNo && r.TaskNo == makeUp.TaskNo && r.RoundNo == makeUp.OriginalRoundNo)));
        makeUpRows.RemoveAll(dummyRows.Contains);

        // Phantom repeats: a pilot twice in a task-round keeps the row with the highest oracle
        // NormalisedScore, matching GS's best-per-original-round aggregation.
        var kept = new List<ScoresRow>();

        foreach (var group in rows.GroupBy(r => (r.TaskNo, r.RoundNo, r.PilotNo)))
        {
            kept.Add(group.Count() == 1
                ? group.First()
                : group.OrderByDescending(row => OracleNormalisedScore(fixture, row)).First());
        }

        // Step 3 — the survivor set must partition cleanly; anything else is a
        // derivation bug and fails loudly here rather than as a score diff.
        var duplicated = kept
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.PilotNo))
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicated is not null)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': draw derivation failed — pilot {duplicated.Key.PilotNo} still appears "
                + $"{duplicated.Count()} times in task {duplicated.Key.TaskNo} round {duplicated.Key.RoundNo} after deduplication.");
        }

        return (kept, makeUpRows, sameRoundRows, dummyRows);
    }

    /// <summary>One whole-group re-flight in the same task-round: its members in SeqNo order and the pilots the registry declares entitled.</summary>
    private sealed record SameRoundReflightGroup(
        int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<ScoresRow> Rows, IReadOnlySet<long> EntitledPilotNos);

    /// <summary>"Dummy A", "Dummy B"... in the group's dummy rows' SeqNo order.</summary>
    private static string DummyLabelOf(ScoresRow row, List<ScoresRow> dummyRows) =>
        $"Dummy {(char)('A' + dummyRows
            .Where(r => r.TaskNo == row.TaskNo && r.RoundNo == row.RoundNo && r.GroupNo == row.GroupNo)
            .OrderBy(r => r.SeqNo).ThenBy(r => r.PilotNo).ToList().IndexOf(row))}";

    private static ReplaySlotKey SlotOf(ScoresRow row) =>
        new(row.TaskNo, row.RoundNo, row.GroupNo, row.ReFlightNo, row.PilotNo);

    /// <summary>A fixture's synthetic slots with tasks resolved. A slot without a task fails loudly
    /// in a multi-task fixture.</summary>
    internal static List<(int TaskNo, int RoundNo, int GroupNo, long PilotNo)> SyntheticSlotsOf(
        IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> slots,
        GliderscoreFixture fixture,
        List<int> taskNosAscending,
        string kind) =>
        [.. slots.Select(slot =>
        {
            if (slot.TaskNo is { } declared)
            {
                return (declared, slot.RoundNo, slot.GroupNo, slot.PilotNo);
            }

            if (taskNosAscending.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': replay.syntheticSlots.{kind} slot (round {slot.RoundNo}, group {slot.GroupNo}, "
                    + $"pilot {slot.PilotNo}) names no taskNo, but the fixture flies {taskNosAscending.Count} tasks per round — "
                    + "name the GliderScore TaskNo (field taskNo).");
            }

            return (taskNosAscending[0], slot.RoundNo, slot.GroupNo, slot.PilotNo);
        })];

    /// <summary>Pairs each same-round re-flight group with its registry declaration; entitlement is
    /// never inferred, and any mismatch or unruled role fails loudly naming the group.</summary>
    private static List<SameRoundReflightGroup> RequireSameRoundReflightDeclarations(
        GliderscoreFixture fixture,
        ClassDefinition definition,
        List<int> taskNosAscending,
        IReadOnlyList<ScoresRow> sameRoundRows,
        IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)> declarations)
    {
        var phaseDefinition = definition.Phases[0];
        var groups = new List<SameRoundReflightGroup>();

        foreach (var group in sameRoundRows
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .OrderBy(g => g.Key.TaskNo).ThenBy(g => g.Key.RoundNo).ThenBy(g => g.Key.GroupNo))
        {
            var (taskNo, roundNo, groupNo) = group.Key;
            var where = $"task {taskNo} round {roundNo} group {groupNo}";
            var declaration = declarations.FirstOrDefault(d => d.TaskNo == taskNo && d.RoundNo == roundNo && d.GroupNo == groupNo);

            if (declaration.EntitledPilotNos is null)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': same-round re-flight group ({where}) has no replay.sameRoundReflights "
                    + "declaration in corpus-registry.json — GliderScore's rows say who re-flew, not who was entitled, "
                    + "so entitlement is never inferred.");
            }

            var rows = group.OrderBy(r => r.SeqNo).ToList();
            var members = rows.Select(r => r.PilotNo).ToHashSet();
            var outsider = declaration.EntitledPilotNos.FirstOrDefault(p => !members.Contains(p), -1);

            if (outsider != -1)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': replay.sameRoundReflights ({where}) names entitled pilot {outsider}, "
                    + "who is not in that re-flight group.");
            }

            var entitled = declaration.EntitledPilotNos.ToHashSet();
            var position = taskNosAscending.IndexOf(taskNo);
            var taskDefinition = phaseDefinition.Tasks.Length == taskNosAscending.Count
                ? phaseDefinition.Tasks[position]
                : phaseDefinition.Tasks.Single(t => t.Code == (TaskByRound(fixture).GetValueOrDefault(roundNo) ?? t.Code));
            var rule = taskDefinition.Reflight ?? definition.Reflight;

            if (entitled.Count > 0 && rule.EntitledScores == ReflightSelection.UndefinedRequiresRuling
                || rows.Count > entitled.Count && rule.OthersScore == ReflightSelection.UndefinedRequiresRuling)
            {
                throw new NotSupportedException(
                    $"Fixture '{fixture.Slug}': same-round re-flight group ({where}) is in task '{taskDefinition.Code}', whose "
                    + "class rule is UndefinedRequiresRuling for the role in use — a re-flight ruling is out of scope for the replay.");
            }

            groups.Add(new SameRoundReflightGroup(taskNo, roundNo, groupNo, rows, entitled));
        }

        var unused = declarations.FirstOrDefault(d => d.EntitledPilotNos is not null
            && !groups.Exists(g => g.TaskNo == d.TaskNo && g.RoundNo == d.RoundNo && g.GroupNo == d.GroupNo));

        if (unused.EntitledPilotNos is not null)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': replay.sameRoundReflights declares task {unused.TaskNo} round {unused.RoundNo} "
                + $"group {unused.GroupNo}, but the fixture has no re-flight rows there.");
        }

        return groups;
    }

    /// <summary>Oracle score keyed by RoundNo, not OriginalRoundNo; a missing cell ranks lowest,
    /// since deduplication only needs an ordering.</summary>
    private static decimal OracleNormalisedScore(GliderscoreFixture fixture, ScoresRow row) =>
        fixture.ExpectedScores.Scores.TryGetValue(
                $"{row.TaskNo}/{row.RoundNo}/{row.GroupNo}/{row.ReFlightNo}/{row.PilotNo}",
                out var cell)
            ? cell.NormalisedScore
            : 0m;

    // The infraction type for the Scores.Penalty column, shared with the literal-record steps.
    internal const string CompetitionPenaltyInfractionType = "competitionPenalty";

    /// <summary>The infraction a penalty row on <paramref name="taskNo"/> records: the pair's mapped one, else the harness's GS-mirrored type.</summary>
    internal static string PenaltyInfractionFor(IReadOnlyDictionary<int, string> mapByTask, int taskNo) =>
        mapByTask.TryGetValue(taskNo, out var infraction) ? infraction : CompetitionPenaltyInfractionType;

    internal const string DiscretionaryPenaltyReason = "recorded in GliderScore; reason not stored";

    /// <summary>Whether the seed class declares the infraction a penalty row on its task would record.</summary>
    internal static bool IsDeclaredPenalty(
        ScoresRow penaltyRow,
        IReadOnlyDictionary<int, string> mapByTask,
        IReadOnlySet<string> declaredInfractions) =>
        declaredInfractions.Contains(PenaltyInfractionFor(mapByTask, penaltyRow.TaskNo));

    /// <summary>One decoded slot value under a metric, on a 1-based flight. FlagValue is set for Flag
    /// metrics; Instrument names the declared tape of a reading, else null.</summary>
    internal sealed record SlotCapture(string Metric, decimal Value, int Flight, bool? FlagValue = null, string? Instrument = null)
    {
        /// <summary>A Flag-metric capture; Value is unused and 0.</summary>
        public static SlotCapture Flag(string metric, bool value, int flight) =>
            new(metric, 0m, flight, value);
    }

    /// <summary>The captures this row contributes, or null, gated on the published definition's
    /// metrics. <paramref name="landingInstrument"/> names a declared tape; null means distance.</summary>
    internal static List<SlotCapture>? CaptureInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, string? landingInstrument = null)
    {
        if (fixture.Competition.Identity.GsCompClass == "F3K")
        {
            return CaptureF3KInputs(fixture, captureGateDefinition, row);
        }

        if (fixture.Competition.Identity.GsCompClass == "F3B")
        {
            return CaptureF3BInputs(fixture, captureGateDefinition, row, landingInstrument);
        }

        return IsF5KFamily(fixture)
            ? CaptureF5KInputs(fixture, captureGateDefinition, row)
            : CaptureDurationInputs(fixture, captureGateDefinition, row, landingInstrument);
    }

    /// <summary>GsCompClass "F5K" and server-path spellings such as "F5K2024", which share the
    /// Flight1..4 capture shape.</summary>
    private static bool IsF5KFamily(GliderscoreFixture fixture) =>
        fixture.Competition.Identity.GsCompClass.StartsWith("F5K", StringComparison.Ordinal);

    /// <summary>Duration capture map: flown iff a packed flight time exists. A flown slot captures
    /// landing and deduction even at zero; only published-definition metrics are captured.</summary>
    private static List<SlotCapture>? CaptureDurationInputs(
        GliderscoreFixture fixture,
        ClassDefinition captureGateDefinition,
        ScoresRow row,
        string? landingInstrument = null,
        bool? flown = null)
    {
        var dur = DurFamilyRow.Of(fixture.Competition)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': no Dur family row — not a duration-family fixture.");

        if (dur.DurNumberOfTimekeepers != 1)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': durNumberOfTimekeepers = {dur.DurNumberOfTimekeepers}. Two-timekeeper "
                + "fixtures are not supported by the harness yet (index.md 'Still open'; story trap 5).");
        }

        if (!(flown ?? row.Time1Mins > 0m))
        {
            return null;
        }

        // Only metrics the published definition declares may be captured.
        var declared = captureGateDefinition.Phases
            .SelectMany(p => p.Tasks)
            .SelectMany(t => t.Metrics)
            .Select(m => m.Name)
            .ToHashSet();

        var captures = new List<SlotCapture>();

        if (declared.Contains("flightTime"))
        {
            captures.Add(new SlotCapture("flightTime", DecodePackedMinutesSeconds(row.Time1Mins), Flight: 1));
        }

        if (declared.Contains("landingDistance"))
        {
            // With a landing tape, row.Landing is submitted as recorded naming it, including 0 for
            // off the tape: no decoding or conversion.
            captures.Add(new SlotCapture("landingDistance", row.Landing, Flight: 1, Instrument: landingInstrument));
        }

        if (declared.Contains("lateLandingDeduction"))
        {
            captures.Add(new SlotCapture("lateLandingDeduction", row.FlightScoreDeduction, Flight: 1));
        }

        // For F5J, FlightScoreDeduction holds launch height in metres. The definitions declare either
        // launchHeight or lateLandingDeduction, never both, so no driver branching is needed.
        if (declared.Contains("launchHeight"))
        {
            captures.Add(new SlotCapture("launchHeight", row.FlightScoreDeduction, Flight: 1));
        }

        // F5J 5.5.11.7 e: a flight without a recorded start height is cancelled and scores zero.
        // So a zero height captures nothing; startHeight and launchHeight are never both declared.
        if (declared.Contains("startHeight") && row.FlightScoreDeduction > 0m)
        {
            captures.Add(new SlotCapture("startHeight", row.FlightScoreDeduction, Flight: 1));
        }

        return captures;
    }

    /// <summary>F3B capture map by TaskNo (1 Duration, 2 Distance, 3 Speed); Updated rows capture
    /// zeros. Speed courseTime is GS's stored raw, so that column does not test timekeeping.</summary>
    private static List<SlotCapture>? CaptureF3BInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, string? landingInstrument)
    {
        var flown = string.Equals(row.Updated, "True", StringComparison.OrdinalIgnoreCase);

        return row.TaskNo switch
        {
            1 => CaptureDurationInputs(fixture, captureGateDefinition, row, landingInstrument, flown),
            2 => CaptureDistanceInputs(fixture, captureGateDefinition, row, flown),
            3 => CaptureSpeedInputs(fixture, captureGateDefinition, row, flown),
            _ => throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': GliderScore TaskNo {row.TaskNo} is not in the F3B capture map (1 Duration, 2 Distance, 3 Speed)."),
        };
    }

    private static List<SlotCapture>? CaptureDistanceInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, bool flown)
    {
        RequireDeclared(fixture, captureGateDefinition, "legs", "Distance");

        return flown ? [new SlotCapture("legs", row.Laps, Flight: 1)] : null;
    }

    private static List<SlotCapture>? CaptureSpeedInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, bool flown)
    {
        var spd = fixture.Competition.FamilyRows.Spd
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': no Spd family row — the Speed timekeeper count is unknown.");

        if (spd.SpdNumberOfTimekeepers is not (1 or 2))
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': spdNumberOfTimekeepers = {spd.SpdNumberOfTimekeepers}. Only one or two "
                + "timekeepers are modelled for Speed.");
        }

        RequireDeclared(fixture, captureGateDefinition, "courseTime", "Speed");

        if (!flown)
        {
            return null;
        }

        var key = $"{row.TaskNo}/{row.RoundNo}/{row.GroupNo}/{row.ReFlightNo}/{row.PilotNo}";
        var stored = fixture.ExpectedScores.Scores.GetValueOrDefault(key)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': Speed row {key} has no oracle cell to read GliderScore's stored raw time from.");

        return stored.RawScore > 0m ? [new SlotCapture("courseTime", stored.RawScore, Flight: 1)] : null;
    }

    private static void RequireDeclared(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, string metric, string task)
    {
        var declared = captureGateDefinition.Phases
            .SelectMany(p => p.Tasks)
            .SelectMany(t => t.Metrics)
            .Any(m => m.Name == metric);

        if (!declared)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': the published class definition declares no '{metric}' metric, which the F3B {task} capture needs.");
        }
    }

    /// <summary>Round to GS task code, empty for non-catalogue fixtures. For F5K every RefHeight
    /// must equal the nlh default, since the NLH prices every launch band.</summary>
    internal static IReadOnlyDictionary<int, string> TaskByRound(GliderscoreFixture fixture)
    {
        if (IsF5KFamily(fixture))
        {
            var rows = fixture.Competition.ScheduleTables?.F5KTaskAndRefHeightByRound?.Rows
                ?? throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': GsCompClass '{fixture.Competition.Identity.GsCompClass}' but competition.json "
                    + "carries no scheduleTables.F5KTaskandRefHeightByRound — an F5K fixture must name its per-round task and NLH.");

            var nlhDefault = fixture.Definition.Parameters.FirstOrDefault(p => p.Name == "nlh")?.DefaultValue?.Number
                ?? throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': the F5K schedule's per-round NLH has no definition default to be guarded against "
                    + "(no Number default on a parameter named 'nlh').");

            foreach (var row in rows)
            {
                if (row.RefHeight != nlhDefault)
                {
                    throw new NotSupportedException(
                        $"Fixture '{fixture.Slug}': round {row.RoundNo} sets RefHeight {row.RefHeight} against the definition's "
                        + $"nlh default {nlhDefault}. A per-round NLH binding (BindParameter, like the f3j-international "
                        + "targetTime precedent) must be authored before this fixture can replay.");
                }
            }

            return rows.ToDictionary(r => r.RoundNo, r => r.Task);
        }

        return fixture.Competition.ScheduleTables?.F3KTaskByRound?.Rows.ToDictionary(r => r.RoundNo, r => r.Task)
            ?? [];
    }

    /// <summary>F3K slot columns per GS task code; each is a flight time, even the Landing and
    /// deduction slots where a task reads them. Task D clamps positionally.</summary>
    internal static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> F3KSlotMap =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["G"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["A(1)"] = ["Laps"],
            ["A(2)"] = ["Laps"],
            ["L"] = ["Laps"],
            ["B(1)"] = ["Laps", "Time1Mins"],
            ["B(2)"] = ["Laps", "Time1Mins"],
            ["D(1)"] = ["Laps", "Time1Mins"],
            ["F"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["C(1)"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["E(1)"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["I"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["J"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["M"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["E"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["K"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["H"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins"],
            ["D"] = [
                "Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs",
                "Landing", "FlightScoreDeduction"],
            ["C(3)"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["X"] = [],
        };

    internal static List<SlotCapture>? CaptureF3KInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row)
    {
        var taskByRound = TaskByRound(fixture);
        var taskCode = taskByRound.GetValueOrDefault(row.RoundNo)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': F3K schedule names no task for round {row.RoundNo}.");

        if (!F3KSlotMap.ContainsKey(taskCode))
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} names GS task '{taskCode}', which is not in "
                + "the F3K slot-column capture map — widen F3KSlotMap with its CalcRawScoreF3K semantics first.");
        }

        // K pairs targets to slot positions, so all five slots are captured, zeros included.
        // H sorts non-zero slots descending, as GS does, before clamping against its descending targets.
        return taskCode switch
        {
            "K" => CaptureKSlotsInSlotOrder(row, F3KSlotMap[taskCode]),
            "H" => CaptureHSlotsSortedDescending(row, F3KSlotMap[taskCode]),
            "E" or "E(1)" when DeclaresTargetTime(captureGateDefinition, taskCode) =>
                CapturePokerSlots(row, F3KSlotMap[taskCode]),
            _ => CaptureSlotsSkippingZeros(fixture, row, taskCode, F3KSlotMap[taskCode]),
        };
    }

    private static bool DeclaresTargetTime(ClassDefinition definition, string taskCode) =>
        definition.Phases
            .SelectMany(p => p.Tasks)
            .Any(t => t.Code == taskCode && t.Metrics.Any(m => m.Name == "targetTime"));

    /// <summary>Poker: GS stores only an achieved slot, so each non-zero slot is one
    /// flight whose target and flight time are both the slot value.</summary>
    private static List<SlotCapture>? CapturePokerSlots(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots
            .Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s)))
            .Where(v => v != 0m)
            .ToList();

        return decoded.Count == 0
            ? null
            : [.. decoded.SelectMany((value, index) => new[]
            {
                new SlotCapture("targetTime", value, Flight: index + 1),
                new SlotCapture("flightTime", value, Flight: index + 1),
            })];
    }

    /// <summary>Task K: all five slots as flights, zeros included, because targets pair to slot
    /// positions. All-zero rows stay flight-less.</summary>
    private static List<SlotCapture>? CaptureKSlotsInSlotOrder(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots.Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s))).ToList();

        return decoded.TrueForAll(v => v == 0m)
            ? null
            : [.. decoded.Select((value, index) => new SlotCapture("flightTime", value, Flight: index + 1))];
    }

    /// <summary>Task H: non-zero slot values sorted descending become flights 1..n.</summary>
    private static List<SlotCapture>? CaptureHSlotsSortedDescending(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots
            .Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s)))
            .Where(v => v != 0m)
            .OrderDescending()
            .ToList();

        return decoded.Count == 0
            ? null
            : [.. decoded.Select((value, index) => new SlotCapture("flightTime", value, Flight: index + 1))];
    }

    private static List<SlotCapture>? CaptureSlotsSkippingZeros(
        GliderscoreFixture fixture, ScoresRow row, string taskCode, IReadOnlyList<string> slots)
    {
        var captures = new List<SlotCapture>();
        var seenNonZero = false;
        var gapAfterNonZero = false;

        foreach (var i in Enumerable.Range(0, slots.Count))
        {
            var decoded = DecodePackedMinutesSeconds(ColumnValue(row, slots[i]));

            if (decoded == 0m)
            {
                // Task D pairs flights to ladder targets by position, so a gap between flown slots would shift
                // later flights onto the wrong rung: fail loudly.
                if (taskCode == "D" && seenNonZero)
                {
                    gapAfterNonZero = true;
                }

                continue;
            }

            if (gapAfterNonZero)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} has an interior zero "
                    + $"in ladder task D's slots (slot {i} follows a gap) — positional targets would mispair.");
            }

            seenNonZero = true;
            captures.Add(new SlotCapture("flightTime", decoded, Flight: captures.Count + 1));
        }

        return captures.Count == 0 ? null : captures;
    }

    // The one slot-name to ScoresRow column mapping, shared with the literal-record self-check.
    internal static decimal ColumnValue(ScoresRow row, string column) => column switch
    {
        "Laps" => row.Laps,
        "Time1Mins" => row.Time1Mins,
        "Time1Secs" => row.Time1Secs,
        "Time2Mins" => row.Time2Mins,
        "Time2Secs" => row.Time2Secs,
        "Landing" => row.Landing,
        "FlightScoreDeduction" => row.FlightScoreDeduction,
        _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown F3K slot column."),
    };

    /// <summary>GS packed mmss.s with Fix truncation toward zero: Fix(v/100)·60 + remainder,
    /// so "500.0" is 300 s.</summary>
    internal static decimal DecodePackedMinutesSeconds(decimal packed)
    {
        var minutes = Math.Truncate(packed / 100m);

        return minutes * 60m + (packed - 100m * minutes);
    }

    /// <summary>F5K capture map from Flight1..4: times are not pre-clamped, GS point payloads not read.
    /// The engine applies 5.5.10.4 (bonus needs 30 s) and 5.5.10.12 flight penalty b (off field).</summary>
    private static List<SlotCapture>? CaptureF5KInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row)
    {
        var declared = captureGateDefinition.Phases
            .SelectMany(phase => phase.Tasks)
            .SelectMany(task => task.Metrics)
            .Select(metric => metric.Name)
            .ToHashSet(StringComparer.Ordinal);

        var taskByRound = TaskByRound(fixture);
        var taskCode = taskByRound.GetValueOrDefault(row.RoundNo)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': F5K schedule names no task for round {row.RoundNo}.");

        var flights = new[] { row.Flight1, row.Flight2, row.Flight3, row.Flight4 }
            .Where(s => !string.IsNullOrEmpty(s))
            .Select(s => DecodeF5KFlightString(s!))
            .Where(IsFlownF5KSlot)
            .ToList();

        if (flights.Count == 0)
        {
            return null;   // flight-less stub row ⇒ NoResult ⇒ cell 0 (D4)
        }

        return taskCode switch
        {
            "B" => CaptureF5BLastFlight(fixture, row, flights, declared),
            "A" or "C" or "D" => [.. flights.SelectMany((flight, index) => F5KFlightCaptures(flight, index + 1, declared))],
            _ => throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} names GS task '{taskCode}', which is not in the "
                + "F5K capture map (this comp's F5KData catalogue is A–D) — widen CaptureF5KInputs with its semantics first."),
        };
    }

    /// <summary>Task B stores only the counted last flight, so earlier launches are padded as zero
    /// flights to give it its true flight.sequence, which sets the launch cost.</summary>
    private static List<SlotCapture> CaptureF5BLastFlight(
        GliderscoreFixture fixture,
        ScoresRow row,
        List<Dictionary<string, string>> flights,
        IReadOnlySet<string> declared)
    {
        if (flights.Count != 1)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} task B stores {flights.Count} flight "
                + "strings — GS stores only the counted last flight; a multi-flight B row is an unwitnessed shape.");
        }

        var launches = (int)F5KNumber(flights[0], "nof", "nbrflts", 1m);

        if (launches is < 1 or > 3)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} task B names NOF={launches} — "
                + "outside the task's maxLaunches of 3.");
        }

        var captures = new List<SlotCapture>();

        foreach (var launch in Enumerable.Range(1, launches - 1))
        {
            captures.AddRange(F5KPlaceholderFlightCaptures(launch, declared));
        }

        captures.AddRange(F5KFlightCaptures(flights[0], launches, declared));

        return captures;
    }

    /// <summary>A launch NOF counts but GS never stored: zero metrics, never selected, holding the
    /// sequence numbers below the counted flight.</summary>
    private static IEnumerable<SlotCapture> F5KPlaceholderFlightCaptures(int sequence, IReadOnlySet<string> declared)
    {
        yield return new SlotCapture("flightTime", 0m, sequence);
        yield return new SlotCapture("launchAltitude", 0m, sequence);
        yield return SlotCapture.Flag("overflewLandingWindow", false, sequence);

        foreach (var landing in F5KLandingFlags(declared, outsidePilotArea: false, outOfField: false, sequence))
        {
            yield return landing;
        }
    }

    private static IEnumerable<SlotCapture> F5KFlightCaptures(
        IReadOnlyDictionary<string, string> flight, int sequence, IReadOnlySet<string> declared)
    {
        yield return new SlotCapture(
            "flightTime", DecodePackedMinutesSeconds(F5KNumber(flight, "ftm", "flttim")), sequence);
        yield return new SlotCapture("launchAltitude", F5KNumber(flight, "hva", "hgtval"), sequence);
        yield return SlotCapture.Flag("overflewLandingWindow", F5KFlag(flight, "lln", "lateldg"), sequence);

        foreach (var landing in F5KLandingFlags(
                     declared, F5KFlag(flight, "lot", "ldgout"), F5KFlag(flight, "oof", "outoffld"), sequence))
        {
            yield return landing;
        }
    }

    /// <summary>The gate definition's landing flags: FAI keeps pilot area and field apart; a single
    /// Launch and Landing Area class takes either tick as landing outside it.</summary>
    private static IEnumerable<SlotCapture> F5KLandingFlags(
        IReadOnlySet<string> declared, bool outsidePilotArea, bool outOfField, int sequence)
    {
        if (declared.Contains("landedInPilotArea"))
        {
            yield return SlotCapture.Flag("landedInPilotArea", !outsidePilotArea, sequence);
        }

        if (declared.Contains("landedOnField"))
        {
            yield return SlotCapture.Flag("landedOnField", !outOfField, sequence);
        }

        if (declared.Contains("landedInLandingArea"))
        {
            yield return SlotCapture.Flag("landedInLandingArea", !(outsidePilotArea || outOfField), sequence);
        }
    }

    // A slot with no time, no launch height and no landing tick holds no flight;
    // GliderScore keeps such slots as empty placeholders.
    private static bool IsFlownF5KSlot(IReadOnlyDictionary<string, string> flight) =>
        F5KNumber(flight, "ftm", "flttim") != 0m
        || F5KNumber(flight, "hva", "hgtval") != 0m
        || F5KFlag(flight, "lot", "ldgout")
        || F5KFlag(flight, "oof", "outoffld");

    /// <summary>A Flight1..4 string as lowercase key to value, merging the server's key layouts
    /// (FltNbr becomes fno); empty values are dropped so readers' defaults apply.</summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Format decoding: lowercases each F5K flight-string key so the server's two key layouts (FNO/fno, FltNbr→fno) collapse onto one case-insensitive token that this decode's own lowercase reader keys match; the tokens come from GliderScore's exported flight strings, the comparison is invariant by construction, and no security or casing-sensitive decision consumes the decoded keys.")]
    private static Dictionary<string, string> DecodeF5KFlightString(string flight)
    {
        var fields = new Dictionary<string, string>();

        foreach (var pair in flight.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);

            if (separator <= 0)
            {
                throw new InvalidOperationException($"Malformed F5K flight string segment '{pair}'.");
            }

            var value = pair[(separator + 1)..];

            if (value.Length > 0)
            {
                fields[pair[..separator].ToLowerInvariant()] = value;
            }
        }

        return fields;
    }

    /// <summary>First key present (current then legacy layout), parsed invariant; fallback when neither appears.</summary>
    private static decimal F5KNumber(
        IReadOnlyDictionary<string, string> flight, string key, string legacyKey, decimal fallback = 0m)
    {
        if (flight.TryGetValue(key, out var current))
        {
            return decimal.Parse(current, System.Globalization.CultureInfo.InvariantCulture);
        }

        return flight.TryGetValue(legacyKey, out var legacy)
            ? decimal.Parse(legacy, System.Globalization.CultureInfo.InvariantCulture)
            : fallback;
    }

    /// <summary>First key present (current then legacy layout) read as a GS boolean; absent = false.</summary>
    private static bool F5KFlag(IReadOnlyDictionary<string, string> flight, string key, string legacyKey)
    {
        if (!flight.TryGetValue(key, out var value))
        {
            flight.TryGetValue(legacyKey, out value);
        }

        return value?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
    }

    // ---------------------------------------------------------------- misc
    // Prescribe returns {value, warnings} when a SHOULD minimum is breached; the warnings are kept here.
    internal IReadOnlyList<Advisory> PrescribeWarnings => this.prescribeWarnings;
    private readonly List<Advisory> prescribeWarnings = [];

    private async Task<T> PostAsync<T>(string path, object command)
    {
        this.commandsIssued++;

        using var response = await client.PostAsJsonAsync(path, command, ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Replay POST {path} returned {(int)response.StatusCode} {response.StatusCode}: {body}");
        }

        using var document = System.Text.Json.JsonDocument.Parse(body);
        if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
            && document.RootElement.TryGetProperty("warnings", out var warningsElement))
        {
            var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(
                warningsElement.GetRawText(), ApiClient.Options) ?? [];
            if (path == "/prescribe-draw" && warnings.Count > 0)
            {
                this.prescribeWarnings.AddRange(warnings);
            }

            return System.Text.Json.JsonSerializer.Deserialize<T>(
                document.RootElement.GetProperty("value").GetRawText(), ApiClient.Options)!;
        }

        return System.Text.Json.JsonSerializer.Deserialize<T>(body, ApiClient.Options)!;
    }
}

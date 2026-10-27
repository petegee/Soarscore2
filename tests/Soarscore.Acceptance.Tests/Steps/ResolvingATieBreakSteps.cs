// kanban/completed/operational-tie-break-resolution.md WI-4 ("Acceptance") —
// step definitions for Features/ResolvingATieBreak.feature. Every step drives
// real HTTP against the real Soarscore.Api (AcceptanceFixture.Client), the
// same discipline RecordingAReflightRulingSteps.cs established.
//
// A self-contained [Binding] class with its own Given/When/Then phrasing:
// Reqnroll binds step regexes assembly-wide, so a regex shared verbatim across
// two Binding classes is an ambiguous match. Nothing here reuses another Steps
// class's phrasing (notably "the leaderboard is requested" and "the contest
// director finalises the competition").
//
// Definition provisioning through Support/Gliderscore/SeedDefinitionLoader —
// the canonical seed JSON via the same ClassDefinitionIngestion.Options a
// human POST to /publish-class-definition binds through — following the
// parallel-run feature's precedent. A missing or stale JSON surfaces here as
// the loader's InvalidOperationException naming the absent file (run
// `dotnet run --project tools/Soarscore.SeedData` to regenerate).
//
// F5L (60-f5l) for the ruling scenarios: UndefinedRequiresRuling on both
// phases, so ANY Score tie pends with no fly-off needed. Raw == 2 * flightTime
// exactly: flightTime stays below the 390 s full-rate band and every flight
// lands 100 m out, past the landing table's last row for zero landing points.
// F3K (10-f3k) for the flown scenario: TieBreakFlyoff after BestDroppedScore,
// a single-drop class (drop gate: 6 completed rounds) where two competitors
// tying on Score AND dropped cell reach the fly-off rung. Six distinct
// single-flight catalogue tasks (A, B, F, G, I, J — no declared metrics, no
// target assignment, no multi-flight selection), every flightTime below every
// task's cap, so raw == flightTime and every normalised score is exact.

using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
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

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ResolvingATieBreakSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly string[] F3KTieBreakTasks = ["A", "B", "F", "G", "I", "J"];

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];

    /// <summary>The two tied competitors — the first two registered — flown identically every round.</summary>
    private List<CompetitorId> tiedPair = [];

    /// <summary>Populated by the pending-query When step, read by its Then steps.</summary>
    private PendingTieBreaksView? pending;

    /// <summary>Populated by each refusing When step, read by its Then.</summary>
    private HttpResponseMessage? refusedOutcome;

    /// <summary>The competitor recorded ahead by the most recent outcome — the order the leaderboard must show.</summary>
    private CompetitorId recordedFirst;

    /// <summary>Outsider placings snapshotted before the outcome is recorded (scenario 2).</summary>
    private readonly Dictionary<CompetitorId, int?> outsiderPlacings = [];

    /// <summary>Leaderboard snapshot (score + placing per competitor) taken when the tie is engineered.</summary>
    private readonly Dictionary<CompetitorId, (decimal Score, int? Placing)> baseline = [];

    /// <summary>The entry opened for each competitor, by ref — amendments target the open entry's flight.</summary>
    private readonly Dictionary<CompetitorId, EntryId> entryIdsByCompetitor = [];

    // ---------------------------------------------------------------- Given

    [Given(@"^an F5L tie-break competition of (\d+) competitors drawn for (one|four) rounds?$")]
    public async Task GivenAnF5LTieBreakCompetitionDrawnForRounds(int competitorCount, string roundsWord)
    {
        var rounds = roundsWord == "four" ? 4 : 1;
        await SetupCompetitionAsync("60-f5l.json", competitorCount, "tiebreak-f5l", $"Tie-Break F5L {Guid.NewGuid():N}");

        // F5L leaves groupSize to the CD (SeedF5L.cs): bound to the whole
        // field so every round draws as one group holding everyone.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/bind-parameter",
            new BindParameter(this.competitionId, "groupSize", MeasuredValue.Of(competitorCount), "The contest director"));

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        // D4: flights require an accepted draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(competitorCount);
    }

    [Given(@"^an F3K tie-break competition of (\d+) competitors drawn for six catalogue rounds$")]
    public async Task GivenAnF3KTieBreakCompetitionDrawnForSixCatalogueRounds(int competitorCount)
    {
        await SetupCompetitionAsync("10-f3k.json", competitorCount, "tiebreak-f3k", $"Tie-Break F3K {Guid.NewGuid():N}");

        // Catalogue-choice phase (SeedF3K.cs): the CD names the task for every
        // round as part of the draw. F3K's MinPerGroup is the literal 5, so a
        // 5-pilot field draws to exactly one group per round.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, F3KTieBreakTasks.Length, F3KTieBreakTasks));
        // D4: flights require an accepted draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(competitorCount);
    }

    [Given(@"^the round (\d+) field flies with the first two tied on top$")]
    public async Task GivenTheRoundFieldFliesWithTheFirstTwoTiedOnTop(int roundOrdinal)
    {
        await FlyF5LRoundAsync(roundOrdinal);
        await SnapshotLeaderboardAsync();
    }

    [Given("^rounds 1 to 3 are flown with the first two tied on top$")]
    public async Task GivenRounds1To3AreFlownWithTheFirstTwoTiedOnTop()
    {
        for (var roundOrdinal = 1; roundOrdinal <= 3; roundOrdinal++)
        {
            await FlyF5LRoundAsync(roundOrdinal);
        }

        await SnapshotLeaderboardAsync();
    }

    [Given("^every round is flown with the first two tied on top$")]
    public async Task GivenEveryRoundIsFlownWithTheFirstTwoTiedOnTop()
    {
        // Six rounds (the F3K drop gate: ApplyWhenRoundsCompletedAtLeast 6)
        // flown identically: the pair ties on Score AND on the dropped cell,
        // so BestDroppedScore cannot separate them and the ladder halts on
        // the TieBreakFlyoff rung.
        for (var roundOrdinal = 1; roundOrdinal <= F3KTieBreakTasks.Length; roundOrdinal++)
        {
            await FlyF3KRoundAsync(roundOrdinal);
        }

        await SnapshotLeaderboardAsync();
    }

    // ----------------------------------------------------------------- When

    [When("^the pending tie-breaks are requested$")]
    public async Task WhenThePendingTieBreaksAreRequested()
    {
        this.pending = await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
    }

    [When("^the CD records the fly-off ordering with the first tied competitor ahead$")]
    public async Task WhenTheCdRecordsTheFlyOffOrderingWithTheFirstTiedCompetitorAhead()
    {
        await SnapshotOutsidersAsync();
        await RecordOutcomeAsync(new TieBreakFlyoff(), this.tiedPair[0], this.tiedPair[1], "One-task fly-off flown, scoresheet with the CD");
    }

    [When("^the CD records a ruling putting the (first|second) tied competitor ahead$")]
    public async Task WhenTheCdRecordsARulingPuttingATiedCompetitorAhead(string which)
    {
        var first = which == "first" ? this.tiedPair[0] : this.tiedPair[1];
        var second = which == "first" ? this.tiedPair[1] : this.tiedPair[0];
        await RecordOutcomeAsync(new UndefinedRequiresRuling(), first, second, "The rulebook states classification and stops; the CD rules");
    }

    [When("^the CD attempts to record a tie-break outcome for an unregistered competitor$")]
    public async Task WhenTheCdAttemptsToRecordATieBreakOutcomeForAnUnregisteredCompetitor() =>
        this.refusedOutcome = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new UndefinedRequiresRuling(),
                [.. new[] { this.tiedPair[0], CompetitorId.New() }.Select((c, i) => new TieBreakOutcomePlacing(c, i + 1))],
                "Typo protection probe",
                "the contest director"));

    [When("^the CD attempts to record a tie-break outcome with gapped placings$")]
    public async Task WhenTheCdAttemptsToRecordATieBreakOutcomeWithGappedPlacings() =>
        this.refusedOutcome = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new UndefinedRequiresRuling(),
                [new TieBreakOutcomePlacing(this.tiedPair[0], 1), new TieBreakOutcomePlacing(this.tiedPair[1], 3)],
                "A gap where dense skip-ahead belongs",
                "the contest director"));

    [When("^the CD attempts to record a fly-off outcome where the class states only a ruling$")]
    public async Task WhenTheCDAttemptsToRecordAFlyOffOutcomeWhereTheClassStatesOnlyARuling() =>
        this.refusedOutcome = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new TieBreakFlyoff(),
                [.. new[] { this.tiedPair[0], this.tiedPair[1] }.Select((c, i) => new TieBreakOutcomePlacing(c, i + 1))],
                "A fly-off the adopted rules never state",
                "the contest director"));

    [When(@"^round (\d+) is flown normally with the tie still pending$")]
    public async Task WhenRoundIsFlownNormallyWithTheTieStillPending(int roundOrdinal)
    {
        // NFR-4's own sentence: entries open and scores are captured exactly
        // as if no tie were pending — the write model does not care.
        await FlyF5LRoundAsync(roundOrdinal);
    }

    [When("^all four rounds are closed$")]
    public async Task WhenAllFourRoundsAreClosed()
    {
        // F5L Validity.MinRounds is 4: finalisation counts rounds flown to a
        // result, i.e. closed task-rounds (the ClosingACompetition precedent).
        // Closing gates nothing about the tie — the pending pair stays pending.
        for (var roundOrdinal = 1; roundOrdinal <= 4; roundOrdinal++)
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/complete-task-round", new CompleteTaskRound(this.competitionId, 0, roundOrdinal, 1));
        }
    }

    [When("^the CD finalises the competition$")]
    public async Task WhenTheCdFinalisesTheCompetition() =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane"));

    // ----------------------------------------------------------------- Then

    [Then(@"^one tie pends over the tied pair sharing place (\d+) under a (ruling|fly-off) directive$")]
    public void ThenOneTiePendsOverTheTiedPairSharingPlaceUnderADirective(int sharedPlace, string kind)
    {
        this.pending.Should().NotBeNull();
        this.pending!.Ties.Should().ContainSingle();

        var tie = this.pending.Ties.Single();
        tie.PhaseOrdinal.Should().Be(0);
        tie.CompetitorRefs.Should().BeEquivalentTo(this.tiedPair);
        tie.SharedPlace.Should().Be(sharedPlace);

        if (kind == "ruling")
        {
            tie.Directive.Should().BeOfType<UndefinedRequiresRuling>();
        }
        else
        {
            tie.Directive.Should().BeOfType<TieBreakFlyoff>();
        }
    }

    [Then("^the leaderboard places the tied pair first and second in the recorded order$")]
    public async Task ThenTheLeaderboardPlacesTheTiedPairFirstAndSecondInTheRecordedOrder()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var first = view.Scores.Single(s => s.CompetitorRef == this.recordedFirst);
        var second = view.Scores.Single(s => s.CompetitorRef == this.tiedPair.Single(c => c != this.recordedFirst));

        first.Disqualified.Should().BeFalse();
        second.Disqualified.Should().BeFalse();
        first.Placing.Should().Be(1);
        second.Placing.Should().Be(2);
    }

    [Then("^the recorded order is reversed on the leaderboard$")]
    public async Task ThenTheRecordedOrderIsReversedOnTheLeaderboard()
    {
        // The second ruling superseded the first (last matching record wins):
        // the same assertion as the recorded order, now under the new record.
        await ThenTheLeaderboardPlacesTheTiedPairFirstAndSecondInTheRecordedOrder();
    }

    [Then("^no tie pends any longer$")]
    public async Task ThenNoTiePendsAnyLonger()
    {
        var pendingTieBreaks = await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        pendingTieBreaks.Ties.Should().BeEmpty();
    }

    [Then("^every outsider keeps their place$")]
    public async Task ThenEveryOutsiderKeepsTheirPlace()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var (competitor, placing) in this.outsiderPlacings)
        {
            view.Scores.Single(s => s.CompetitorRef == competitor).Placing.Should().Be(placing);
        }
    }

    [Then("^the tie-break outcome is refused with (.+)$")]
    public async Task ThenTheTieBreakOutcomeIsRefusedWith(string code)
    {
        this.refusedOutcome.Should().NotBeNull();
        this.refusedOutcome!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.refusedOutcome.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be(code);
    }

    [Then("^the leaderboard is unchanged and the tie still pends$")]
    public async Task ThenTheLeaderboardIsUnchangedAndTheTieStillPends()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Should().HaveCount(this.baseline.Count);
        foreach (var scoreView in view.Scores)
        {
            var (score, placing) = this.baseline[scoreView.CompetitorRef];
            scoreView.Score.Should().Be(score);
            scoreView.Placing.Should().Be(placing);
        }

        var pendingTieBreaks = await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        pendingTieBreaks.Ties.Should().ContainSingle();
        pendingTieBreaks.Ties.Single().CompetitorRefs.Should().BeEquivalentTo(this.tiedPair);
    }

    [Then("^the leaderboard is unchanged and the tie still pends over the original pair$")]
    public Task ThenTheLeaderboardIsUnchangedAndTheTieStillPendsOverTheOriginalPair()
    {
        // Trap 3 (union), S1: an outcome naming a SUPERSET of the halted
        // group's refs never matches it (FindMatchingOutcome requires exact
        // key-set equality) — the same inertness the shared step pins.
        return ThenTheLeaderboardIsUnchangedAndTheTieStillPends();
    }

    [Then("^the tie-break leaderboard computes$")]
    public async Task ThenTheTieBreakLeaderboardComputes()
    {
        var response = await Client.GetAsync(new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute), Xunit.TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Then("^the tie still pends over the same pair$")]
    public async Task ThenTheTieStillPendsOverTheSamePair()
    {
        var pendingTieBreaks = await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        pendingTieBreaks.Ties.Should().ContainSingle();
        pendingTieBreaks.Ties.Single().CompetitorRefs.Should().BeEquivalentTo(this.tiedPair);
    }

    [Then(@"^finalisation succeeds declaring the tied pair shared at place (\d+)$")]
    public async Task ThenFinalisationSucceedsDeclaringTheTiedPairSharedAtPlace(int sharedPlace)
    {
        // Finalisation declares what the engine derived — the shared places,
        // exactly as derived (D5): no pending-tie check gates it.
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var finalisation = view.Competition.Finalisations.Should().ContainSingle().Subject;

        finalisation.By.Should().Be("CD Jane");

        var leaderboard = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var declared in finalisation.DeclaredResults)
        {
            var derived = leaderboard.Scores.Single(s => s.CompetitorRef == declared.CompetitorRef);
            declared.Aggregate.Should().Be(derived.Score);
            declared.Placing.Should().Be(derived.Placing);
        }

        foreach (var member in this.tiedPair)
        {
            finalisation.DeclaredResults.Single(d => d.CompetitorRef == member).Placing.Should().Be(sharedPlace);
        }
    }

    // --------------------------------------------------------------- helpers

    private async Task SetupCompetitionAsync(string seedFileName, int competitorCount, string emailPrefix, string competitionName)
    {
        // The corpus seed class through the same ingestion options a human
        // POST uses (SeedDefinitionLoader) — the parallel-run precedent.
        var definition = SeedDefinitionLoader.Load(seedFileName);
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition(competitionName, "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        for (var i = 0; i < competitorCount; i++)
        {
            var email = $"pilot-{emailPrefix}-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }

        this.tiedPair = [this.competitors[0], this.competitors[1]];
    }

    /// <summary>
    /// One F5L round flown with the tied pair identical on top (300 s each)
    /// and two distinct outsiders below (270 s, 240 s) — raw 600/540/480,
    /// normalised 1000/900/800, the pair tied on Score with no comparator to
    /// separate them (this file's header).
    /// </summary>
    private async Task FlyF5LRoundAsync(int roundOrdinal)
    {
        var group = await ResolveGroupAsync(roundOrdinal);
        group.CompetitorRefs.Should().HaveCount(4);

        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.tiedPair[0]] = 300m,
            [this.tiedPair[1]] = 300m,
            [this.competitors[2]] = 270m,
            [this.competitors[3]] = 240m,
        };

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF5LFlightAsync(roundOrdinal, group.Id, competitorRef, times[competitorRef]);
        }
    }

    /// <summary>
    /// One F3K round flown with the tied pair identical on top (100 s each)
    /// and three distinct outsiders below (80/60/40 s) — under every flown
    /// task's cap (this file's header), so raw == flightTime and every
    /// normalised score is exact.
    /// </summary>
    private async Task FlyF3KRoundAsync(int roundOrdinal)
    {
        var group = await ResolveGroupAsync(roundOrdinal);
        group.CompetitorRefs.Should().HaveCount(5);

        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.tiedPair[0]] = 100m,
            [this.tiedPair[1]] = 100m,
            [this.competitors[2]] = 80m,
            [this.competitors[3]] = 60m,
            [this.competitors[4]] = 40m,
        };

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF3KFlightAsync(roundOrdinal, group.Id, competitorRef, times[competitorRef]);
        }
    }

    private async Task RecordOutcomeAsync(TieBreakDirective directive, CompetitorId first, CompetitorId second, string reason)
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                directive,
                [new TieBreakOutcomePlacing(first, 1), new TieBreakOutcomePlacing(second, 2)],
                reason,
                "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        this.recordedFirst = first;
    }

    private async Task SnapshotOutsidersAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        this.outsiderPlacings.Clear();
        foreach (var score in view.Scores.Where(s => !this.tiedPair.Contains(s.CompetitorRef)))
        {
            this.outsiderPlacings[score.CompetitorRef] = score.Placing;
        }
    }

    private async Task SnapshotLeaderboardAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        this.baseline.Clear();
        foreach (var score in view.Scores)
        {
            this.baseline[score.CompetitorRef] = (score.Score, score.Placing);
        }
    }

    private async Task<Group> ResolveGroupAsync(int roundOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);
        return round.TaskRounds.Single().Groups.Single();
    }

    /// <summary>
    /// Opens an entry, opens its one flight, and captures the two F5L task D
    /// metrics without a when-not-recorded default — flightTime and
    /// landingDistance. Every other metric resolves to its recorded-exception
    /// absence default (this file's header).
    /// </summary>
    private async Task CaptureF5LFlightAsync(int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));
        this.entryIdsByCompetitor[competitorRef] = entryId;

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)
    }

    /// <summary>
    /// Opens an entry, opens its one flight, and captures the F3F speed task's
    /// courseTime plus its four compliance predicates (SeedF3F.cs validity) —
    /// the raw result IS the elapsed time and the direction inverts it, so
    /// identical times tie.
    /// </summary>
    private async Task CaptureF3FFlightAsync(int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal courseTime)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));
        this.entryIdsByCompetitor[competitorRef] = entryId;

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "courseTime", MeasuredValue.Of(courseTime));
        await CaptureAsync(entryId, "modelIntact", MeasuredValue.Of(true));
        await CaptureAsync(entryId, "clearedPlaneWithin5s", MeasuredValue.Of(true));
        await CaptureAsync(entryId, "seenEnteringCourse", MeasuredValue.Of(true));
        await CaptureAsync(entryId, "flownWithinRules", MeasuredValue.Of(true));
    }

    /// <summary>
    /// Opens an entry, opens its one flight, and captures flightTime plus the
    /// two F3K class-wide flight voids as compliance (landed within the
    /// window, launched in working time) — one flight suffices for every
    /// flown task's selection (Last/LastN/BestN all take what is there).
    /// </summary>
    private async Task CaptureF3KFlightAsync(int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "landedWithinWindow", MeasuredValue.Of(true));
        await CaptureAsync(entryId, "launchedInWorkingTime", MeasuredValue.Of(true));
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));

    // ---------------------------------------------------------------- WI-3: New scenario steps

    [When("^the CD records a ruling for three competitors including the tied pair and an outsider$")]
    public async Task WhenTheCdRecordsARulingForThreeCompetitorsIncludingTheTiedPairAndAnOutsider()
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new UndefinedRequiresRuling(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 2),
                    new TieBreakOutcomePlacing(this.competitors[2], 3),
                ],
                "Superset probe",
                "the contest director"));
        this.refusedOutcome = response;
    }

    [When("^the third tied competitor is disqualified$")]
    public async Task WhenTheThirdTiedCompetitorIsDisqualified()
    {
        // F3F declares the only Disqualify infraction in the corpus
        // (prohibitedTelemetry, F3F.1.2); the competition-scoped record
        // flags the competitor and the ranking drops them.
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-competition-penalty",
            new RecordCompetitionPenalty(this.competitionId, "prohibitedTelemetry", PenaltyScope.Competition, this.competitors[2], null, "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [When("^the first tied competitor is disqualified$")]
    public async Task WhenTheFirstTiedCompetitorIsDisqualified()
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-competition-penalty",
            new RecordCompetitionPenalty(this.competitionId, "prohibitedTelemetry", PenaltyScope.Competition, this.tiedPair[0], null, "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Given("^the round 1 field flies with NO tie on top$")]
    public async Task GivenTheRound1FieldFliesWithNoTieOnTop()
    {
        var group = await ResolveGroupAsync(1);
        group.CompetitorRefs.Should().HaveCount(4);

        // First two distinct, rest below
        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.tiedPair[0]] = 310m,  // distinct
            [this.tiedPair[1]] = 300m,  // distinct
            [this.competitors[2]] = 270m,
            [this.competitors[3]] = 240m,
        };

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF5LFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [Given("^the round 1 field flies with the first three tied on top$")]
    public async Task GivenTheRound1FieldFliesWithTheFirstThreeTiedOnTop()
    {
        var group = await ResolveGroupAsync(1);
        group.CompetitorRefs.Should().HaveCount(4);

        // Three-way tie on top (300s each), one outsider below — the dense
        // numbering scenario's field.
        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.tiedPair[0]] = 300m,
            [this.tiedPair[1]] = 300m,
            [this.competitors[2]] = 300m,
            [this.competitors[3]] = 240m,
        };

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF5LFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [Given("^the round 1 field flies with two separate tied pairs at different scores$")]
    public async Task GivenTheRound1FieldFliesWithTwoSeparateTiedPairsAtDifferentScores()
    {
        var group = await ResolveGroupAsync(1);
        group.CompetitorRefs.Should().HaveCount(6);

        // Pair 1 at top (300s each), Pair 2 at second (270s each), outsiders below
        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.competitors[0]] = 300m,
            [this.competitors[1]] = 300m,
            [this.competitors[2]] = 270m,
            [this.competitors[3]] = 270m,
            [this.competitors[4]] = 240m,
            [this.competitors[5]] = 210m,
        };

        this.tiedPair = [this.competitors[0], this.competitors[1]];

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF5LFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [Given("^the round 1 field flies with an outsider ahead and two tied at place 2$")]
    public async Task GivenTheRound1FieldFliesWithAnOutsiderAheadAndTwoTiedAtPlace2()
    {
        var group = await ResolveGroupAsync(1);
        group.CompetitorRefs.Should().HaveCount(5);

        // Competitor 0 ahead (310s), tied pair at 300s each
        var times = new Dictionary<CompetitorId, decimal>
        {
            [this.competitors[0]] = 310m,
            [this.competitors[1]] = 300m,
            [this.competitors[2]] = 300m,
            [this.competitors[3]] = 270m,
            [this.competitors[4]] = 240m,
        };

        this.tiedPair = [this.competitors[1], this.competitors[2]];

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF5LFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [When("^the CD records a ruling resolving the first tied pair$")]
    public async Task WhenTheCdRecordsARulingResolvingTheFirstTiedPair()
    {
        await RecordOutcomeAsync(new UndefinedRequiresRuling(), this.tiedPair[0], this.tiedPair[1], "First pair resolved");
    }

    [When("^the CD records a ruling for the top two competitors$")]
    public async Task WhenTheCdRecordsARulingForTheTopTwoCompetitors()
    {
        // I14: the outcome is recorded BEFORE any tie exists — it becomes
        // effective when the tie later forms.
        await RecordOutcomeAsync(new UndefinedRequiresRuling(), this.tiedPair[0], this.tiedPair[1], "Recorded before the tie existed");
    }

    [When("^the CD attempts to record a ruling placing the first two at 1 and the third at 2$")]
    public async Task WhenTheCdAttemptsToRecordARulingPlacingTheFirstTwoAt1AndTheThirdAt2()
    {
        // [1,1,2] breaks the skip-ahead convention (after a 2-way tie at
        // place 1 the next place is 3) — the decide refuses it.
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new UndefinedRequiresRuling(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 1),
                    new TieBreakOutcomePlacing(this.competitors[2], 2),
                ],
                "Dense numbering [1,1,2]",
                "the contest director"));
        this.refusedOutcome = response;
    }

    [When("^the CD records a ruling placing the first two at 1 and the third at 3$")]
    public async Task WhenTheCdRecordsARulingPlacingTheFirstTwoAt1AndTheThirdAt3()
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new UndefinedRequiresRuling(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 1),
                    new TieBreakOutcomePlacing(this.competitors[2], 3),
                ],
                "Skip-ahead numbering [1,1,3]",
                "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        this.recordedFirst = this.tiedPair[0];
    }

    [Then(@"^one tie pends over the remaining first competitor sharing place (\d+)$")]
    public void ThenOneTiePendsOverTheRemainingFirstCompetitorSharingPlace(int sharedPlace)
    {
        this.pending.Should().NotBeNull();
        this.pending!.Ties.Should().ContainSingle();

        var tie = this.pending.Ties.Single();
        tie.CompetitorRefs.Should().ContainSingle().Which.Should().Be(this.tiedPair[0]);
        tie.SharedPlace.Should().Be(sharedPlace);
        tie.Directive.Should().BeOfType<UndefinedRequiresRuling>();
    }

    [Then(@"^one tie pends over the remaining two sharing place (\d+)$")]
    public void ThenOneTiePendsOverTheRemainingTwoSharingPlace(int sharedPlace)
    {
        // Trap 4 through the API (domain I3): the outcome named the trio; the
        // DQ of one member reshapes the group to the remaining two, the
        // outcome stops matching, and they re-pend at the shared place.
        this.pending.Should().NotBeNull();
        this.pending!.Ties.Should().ContainSingle();

        var tie = this.pending.Ties.Single();
        tie.PhaseOrdinal.Should().Be(0);
        tie.CompetitorRefs.Should().BeEquivalentTo([this.tiedPair[0], this.tiedPair[1]]);
        tie.SharedPlace.Should().Be(sharedPlace);
        tie.Directive.Should().BeOfType<ClassificationRounds>();
    }

    [Then(@"^one tie pends over the tied trio sharing place (\d+)$")]
    public void ThenOneTiePendsOverTheTiedTrioSharingPlace(int sharedPlace)
    {
        // The recorded outcome named the pair; a third competitor joining the
        // tie changes the group's ref set, so the outcome stops matching and
        // the trio re-pends.
        this.pending.Should().NotBeNull();
        this.pending!.Ties.Should().ContainSingle();

        var tie = this.pending.Ties.Single();
        tie.PhaseOrdinal.Should().Be(0);
        tie.CompetitorRefs.Should().BeEquivalentTo([this.tiedPair[0], this.tiedPair[1], this.competitors[2]]);
        tie.SharedPlace.Should().Be(sharedPlace);
        tie.Directive.Should().BeOfType<UndefinedRequiresRuling>();
    }

    [Then("^two ties pend at different shared places$")]
    public void ThenTwoTiesPendAtDifferentSharedPlaces()
    {
        this.pending.Should().NotBeNull();
        this.pending!.Ties.Should().HaveCount(2);

        var places = this.pending.Ties.Select(t => t.SharedPlace).ToHashSet();
        places.Should().HaveCount(2);
    }

    [Then("^the first pair is resolved and the second pair still pends$")]
    public async Task ThenTheFirstPairIsResolvedAndTheSecondPairStillPends()
    {
        var pendingTieBreaks = await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        pendingTieBreaks.Ties.Should().ContainSingle();
        // The second pair should be the remaining pending
        pendingTieBreaks.Ties.Single().CompetitorRefs.Should().BeEquivalentTo([this.competitors[2], this.competitors[3]]);
    }

    [Then("^the leaderboard places the first two at 1 and the third at 3$")]
    public async Task ThenTheLeaderboardPlacesTheFirstTwoAt1AndTheThirdAt3()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[0]).Placing.Should().Be(1);
        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[1]).Placing.Should().Be(1);
        view.Scores.Single(s => s.CompetitorRef == this.competitors[2]).Placing.Should().Be(3);
    }

    [Then("^finalisation succeeds declaring the tied pair at places 1 and 2$")]
    public async Task ThenFinalisationSucceedsDeclaringTheTiedPairAtPlaces1And2()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        // Re-finalisation appends a second Finalisation (S7); the assertion
        // reads the most recent one.
        var finalisation = view.Competition.Finalisations.Last();

        var leaderboard = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var declared in finalisation.DeclaredResults)
        {
            var derived = leaderboard.Scores.Single(s => s.CompetitorRef == declared.CompetitorRef);
            declared.Aggregate.Should().Be(derived.Score);
            declared.Placing.Should().Be(derived.Placing);
        }

        finalisation.DeclaredResults.Single(d => d.CompetitorRef == this.tiedPair[0]).Placing.Should().Be(1);
        finalisation.DeclaredResults.Single(d => d.CompetitorRef == this.tiedPair[1]).Placing.Should().Be(2);
    }

    [When("^the round 1 field is amended so the top two are now tied$")]
    public async Task WhenTheRound1FieldIsAmendedSoTheTopTwoAreNowTied()
    {
        // Amend the still-open entry's captured flightTime to match the
        // first competitor — /amend-measurement, not a re-opened entry.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/amend-measurement",
            new AmendMeasurement(
                this.entryIdsByCompetitor[this.tiedPair[1]], 1, "flightTime", MeasuredValue.Of(310m),
                "the first flight was mistyped", "the contest director"));
    }

    [When("^the third competitor's score is amended to join the tie$")]
    public async Task WhenTheThirdCompetitorsScoreIsAmendedToJoinTheTie()
    {
        // The outcome was recorded over the original pair; a THIRD competitor
        // joining the tie changes the group's ref set, so the outcome stops
        // matching and the larger tie surfaces as pending again.
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/amend-measurement",
            new AmendMeasurement(
                this.entryIdsByCompetitor[this.competitors[2]], 1, "flightTime", MeasuredValue.Of(300m),
                "the third flight was mistyped", "the contest director"));
    }

    [When("^the CD finalises the competition again$")]
    public async Task WhenTheCdFinalisesTheCompetitionAgain()
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane"));
    }

    [When("^the CD records a fly-off outcome leaving the two tied on the fly-off score$")]
    public async Task WhenTheCdRecordsAFlyOffOutcomeLeavingTheTwoTiedOnTheFlyOffScore()
    {
        // The fly-off itself left the pair with identical scores: the outcome
        // records them at the SAME place ([1,1], a well-formed 2-way tie).
        // No dormant comparator rung follows F3K's fly-off, so the recorded
        // tie settles them at the shared place (the F3J stance). The
        // comparator direction for prior-phase figures is single-phase-
        // unreachable (D9) and stays with the RankingEngine domain tests.
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new TieBreakFlyoff(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 1),
                ],
                "Fly-off flown, scores tied",
                "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        this.recordedFirst = this.tiedPair[0];
    }

    [Then("^the leaderboard places the tied pair shared at place 1$")]
    public async Task ThenTheLeaderboardPlacesTheTiedPairSharedAtPlace1()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[0]).Placing.Should().Be(1);
        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[1]).Placing.Should().Be(1);
    }

    // --------------------------------------------------- F3F trap-4 scenarios
    //
    // F3F is the corpus's only class with a Disqualify infraction
    // (prohibitedTelemetry, F3F.1.2) AND a recordable halt (ClassificationRounds,
    // F3F.1.13) — the trap-4 reshaping (domain test Dq_reshapes_group_outcome_inert)
    // is only reachable through the API here.

    [Given(@"^an F3F tie-break competition of (\d+) competitors drawn for one round$")]
    public async Task GivenAnF3FTieBreakCompetitionDrawnForOneRound(int competitorCount)
    {
        await SetupCompetitionAsync("70-f3f.json", competitorCount, "tiebreak-f3f", $"Tie-Break F3F {Guid.NewGuid():N}");

        // F3F's only parameter is recorded-only (SeedF3F.cs: nothing reads
        // it); bound before flying at its declared point so the log is whole.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/bind-parameter",
            new BindParameter(this.competitionId, "reflightAfterNPilots", MeasuredValue.Of(5m), "The contest director"));

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, 1));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(competitorCount);
    }

    [Given("^the F3F round 1 field flies with the first three tied on top$")]
    public async Task GivenTheF3FRound1FieldFliesWithTheFirstThreeTiedOnTop()
    {
        var group = await ResolveGroupAsync(1);

        // F3F is LowerIsBetter (Rate on courseTime): identical times tie on
        // top; the rest of the field flies distinctly below.
        var tied = new HashSet<CompetitorId> { this.tiedPair[0], this.tiedPair[1], this.competitors[2] };
        var times = this.competitors.ToDictionary(
            c => c,
            c => tied.Contains(c) ? 30.0m : 33.0m + this.competitors.IndexOf(c));

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF3FFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [Given("^the F3F round 1 field flies with the first two tied on top$")]
    public async Task GivenTheF3FRound1FieldFliesWithTheFirstTwoTiedOnTop()
    {
        var group = await ResolveGroupAsync(1);

        var tied = new HashSet<CompetitorId> { this.tiedPair[0], this.tiedPair[1] };
        var times = this.competitors.ToDictionary(
            c => c,
            c => tied.Contains(c) ? 30.0m : 33.0m + this.competitors.IndexOf(c));

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureF3FFlightAsync(1, group.Id, competitorRef, times[competitorRef]);
        }
        await SnapshotLeaderboardAsync();
    }

    [When("^the CD records a classification-rounds outcome placing the three 1, 2 and 3$")]
    public async Task WhenTheCdRecordsAClassificationRoundsOutcomePlacingTheThree123()
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new ClassificationRounds(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 2),
                    new TieBreakOutcomePlacing(this.competitors[2], 3),
                ],
                "Classification rounds flown",
                "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        this.recordedFirst = this.tiedPair[0];
    }

    [When("^the CD records a classification-rounds outcome placing the pair 1 and 2$")]
    public async Task WhenTheCdRecordsAClassificationRoundsOutcomePlacingThePair12()
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId,
                0,
                new ClassificationRounds(),
                [
                    new TieBreakOutcomePlacing(this.tiedPair[0], 1),
                    new TieBreakOutcomePlacing(this.tiedPair[1], 2),
                ],
                "Classification rounds flown",
                "the contest director"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        this.recordedFirst = this.tiedPair[0];
    }

    [Then("^the leaderboard places the three at places 1, 2 and 3$")]
    public async Task ThenTheLeaderboardPlacesTheThreeAtPlaces123()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[0]).Placing.Should().Be(1);
        view.Scores.Single(s => s.CompetitorRef == this.tiedPair[1]).Placing.Should().Be(2);
        view.Scores.Single(s => s.CompetitorRef == this.competitors[2]).Placing.Should().Be(3);
    }

    [Then("^the survivor is placed first and the disqualified competitor is flagged and unplaced$")]
    public async Task ThenTheSurvivorIsPlacedFirstAndTheDisqualifiedCompetitorIsFlaggedAndUnplaced()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        // RankingEngine drops disqualified competitors from the ranking
        // entirely: the survivor inherits place 1 outright, the DQ'd
        // competitor is flagged and carries no placing.
        var survivor = view.Scores.Single(s => s.CompetitorRef == this.tiedPair[1]);
        survivor.Placing.Should().Be(1);
        survivor.Disqualified.Should().BeFalse();

        var disqualified = view.Scores.Single(s => s.CompetitorRef == this.tiedPair[0]);
        disqualified.Disqualified.Should().BeTrue();
        disqualified.Placing.Should().BeNull();
    }
}

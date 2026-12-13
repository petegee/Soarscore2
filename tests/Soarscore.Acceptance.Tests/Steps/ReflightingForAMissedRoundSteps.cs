// Make-ups use F5J: one task every round, so the slot resolves. F3K's distinct tasks (F3K.10)
// suit the refusals and Replacement (F3K.9.6). F5J times 250..500 (winner 500); F3K winner 300.

using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ReflightingForAMissedRoundSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

    private CompetitionId competitionId;

    /// <summary>The competitor whose missed round the make-up fills.</summary>
    private CompetitorId makeUpPilot;

    /// <summary>Flight time == raw score, constant per competitor across rounds (this file's header).</summary>
    private readonly Dictionary<CompetitorId, decimal> flightTimeByCompetitor = [];

    /// <summary>Which metric set a captured flight needs — the two classes' tasks declare different ones.</summary>
    private bool isF3K;

    private HttpResponseMessage? refusedResponse;

    // ---------------------------------------------------------------- Given

    [Given(@"^an F5J competition of (\d+) competitors is under way with (\d+) drawn rounds?$")]
    public async Task GivenAnF5JCompetitionIsUnderWay(int competitorCount, int rounds) =>
        await CreateCompetitionAsync(F5JDefinition, isF3K: false, "Makeup F5J", competitorCount, rounds, taskRefs: null, firstTime: 250m, step: 50m);

    [Given(@"^an F3K competition of (\d+) competitors has (\d+) rounds drawn for tasks A, B and D$")]
    public async Task GivenAnF3KCompetitionHasRoundsDrawnForTasksAbAndD(int competitorCount, int rounds)
    {
        // F3K's catalogue-choice draw demands a distinct task per round, so the counts must match.
        rounds.Should().Be(3);
        await CreateCompetitionAsync(F3KDefinition, isF3K: true, "Makeup F3K", competitorCount, rounds, ["A", "B", "D"], firstTime: 300m, step: -30m);
    }

    [Given(@"^an F3K competition of (\d+) competitors has a single round drawn for task A$")]
    public async Task GivenAnF3KCompetitionHasASingleRoundDrawnForTaskA(int competitorCount) =>
        await CreateCompetitionAsync(F3KDefinition, isF3K: true, "Makeup F3K", competitorCount, 1, ["A"], firstTime: 300m, step: -30m);

    [Given(@"^every competitor but the make-up pilot has flown round (\d+)$")]
    public async Task GivenEveryCompetitorButTheMakeUpPilotHasFlownRound(int roundOrdinal) =>
        await FlyRoundAsync(roundOrdinal, skipTheMakeUpPilot: true);

    [Given(@"^every competitor has flown round (\d+)$")]
    public async Task GivenEveryCompetitorHasFlownRound(int roundOrdinal) =>
        await FlyRoundAsync(roundOrdinal, skipTheMakeUpPilot: false);

    [Given("^the whole field flies the drawn group with distinct flight times$")]
    public async Task GivenTheWholeFieldFliesTheDrawnGroup()
    {
        var group = await SingleGroupAsync(1);
        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureFlightAsync(1, group.Id, competitorRef, this.flightTimeByCompetitor[competitorRef], ReflightRole.Original, null, null);
        }
    }

    [Given(@"^the make-up pilot has flown a make-up in round (\d+)'s group counting for round (\d+)$")]
    public async Task GivenTheMakeUpPilotHasFlownAMakeUp(int hostingRoundOrdinal, int countsForRoundOrdinal) =>
        await FlyMakeUpAsync(hostingRoundOrdinal, countsForRoundOrdinal);

    // ----------------------------------------------------------------- When

    [When(@"^the make-up pilot flies a make-up in round (\d+)'s group counting for round (\d+)$")]
    public async Task WhenTheMakeUpPilotFliesAMakeUp(int hostingRoundOrdinal, int countsForRoundOrdinal) =>
        await FlyMakeUpAsync(hostingRoundOrdinal, countsForRoundOrdinal);

    [When(@"^the make-up pilot flies two make-ups in round (\d+)'s group, counting for rounds (\d+) and (\d+)$")]
    public async Task WhenTheMakeUpPilotFliesTwoMakeUps(int hostingRoundOrdinal, int firstDestination, int secondDestination)
    {
        var group = await SingleGroupAsync(hostingRoundOrdinal);

        // The Original and two Entitled make-ups share one task-round, one candidate per slot:
        // 200 s -> 400 and 300 s -> 600 against the 500 s winner, leaving its basis untouched.
        await CaptureFlightAsync(
            hostingRoundOrdinal, group.Id, this.makeUpPilot, 200m,
            ReflightRole.Entitled, firstDestination, $"Round {firstDestination} launch equipment fault");
        await CaptureFlightAsync(
            hostingRoundOrdinal, group.Id, this.makeUpPilot, 300m,
            ReflightRole.Entitled, secondDestination, $"Round {secondDestination} launch equipment fault");
    }

    [When(@"^the make-up pilot attempts a make-up in round (\d+)'s group counting for round (\d+)$")]
    public async Task WhenTheMakeUpPilotAttemptsAMakeUp(int hostingRoundOrdinal, int countsForRoundOrdinal)
    {
        var group = await SingleGroupAsync(hostingRoundOrdinal);
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, hostingRoundOrdinal, 1, group.Id, this.makeUpPilot, ReflightRole.Entitled, countsForRoundOrdinal, $"Round {countsForRoundOrdinal} launch equipment fault"));
    }

    [When(@"^the CD attempts to open an original entry in round (\d+) counting for round (\d+)$")]
    public async Task WhenTheCdAttemptsToOpenAnOriginalEntryCountingForRound(int roundOrdinal, int countsForRoundOrdinal)
    {
        var group = await SingleGroupAsync(roundOrdinal);
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, roundOrdinal, 1, group.Id, this.makeUpPilot, ReflightRole.Original, countsForRoundOrdinal, "Round 1 launch equipment fault"));
    }

    [When(@"^the CD attempts to open a make-up in round (\d+) counting for round (\d+)$")]
    public async Task WhenTheCdAttemptsToOpenAMakeUpCountingForRound(int roundOrdinal, int countsForRoundOrdinal)
    {
        var group = await SingleGroupAsync(roundOrdinal);
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, roundOrdinal, 1, group.Id, this.makeUpPilot, ReflightRole.Entitled, countsForRoundOrdinal, $"Round {countsForRoundOrdinal} launch equipment fault"));
    }

    [When(@"^the CD attempts to open a make-up in round (\d+) counting for round (\d+) without a reason$")]
    public async Task WhenTheCdAttemptsToOpenAMakeUpWithoutReason(int roundOrdinal, int countsForRoundOrdinal)
    {
        var group = await SingleGroupAsync(roundOrdinal);
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, roundOrdinal, 1, group.Id, this.makeUpPilot, ReflightRole.Entitled, countsForRoundOrdinal));
    }

    [When("^the CD attempts to open an original entry for the drawn pilot into the other group$")]
    public async Task WhenTheCdAttemptsToOpenAnOriginalEntryIntoTheOtherGroup()
    {
        // A 12-pilot F5J field draws two groups of 6; only reflight roles skip the drawn check,
        // so an Original into the wrong group is still refused.
        var groups = await ResolveGroupsAsync(1);
        groups.Should().HaveCount(2);

        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, groups[1].Id, groups[0].CompetitorRefs[0]));
    }

    [When("^the group's winner re-flies with the same group, flying a shorter time$")]
    public async Task WhenTheGroupsWinnerRefliestWithTheSameGroup()
    {
        var group = await SingleGroupAsync(1);
        var winner = this.flightTimeByCompetitor.MaxBy(kv => kv.Value).Key;

        // Role Entitled with no counts-for or reason: the entry counts for its own round.
        await CaptureFlightAsync(1, group.Id, winner, 150m, ReflightRole.Entitled, null, null);
    }

    // ----------------------------------------------------------------- Then

    [Then("^the make-up pilot's missed round is scored at their make-up's normalised score, not a zero$")]
    public async Task ThenTheMakeUpPilotsMissedRoundIsScoredAtTheirMakeUpsNormalisedScore()
    {
        var view = await LeaderboardAsync();
        var score = view.Scores.Single(s => s.CompetitorRef == this.makeUpPilot);
        score.Disqualified.Should().BeFalse();

        // The make-up normalises in its hosting group (300 s -> 600) and fills the missed slot.
        // 600 + 500 + 500 only; a zero or dropped cell gives 1000, a collapse 1100.
        var expected = 1000m * 300m / 500m + 2 * 2m * this.flightTimeByCompetitor[this.makeUpPilot];
        score.Score.Should().Be(expected);
        score.Score.Should().Be(1600m);
    }

    [Then("^a competitor who flew every round keeps the sum of their three round scores$")]
    public async Task ThenACompetitorWhoFlewEveryRoundKeepsTheSumOfTheirThreeRoundScores()
    {
        var view = await LeaderboardAsync();
        var control = this.flightTimeByCompetitor.MaxBy(kv => kv.Value).Key; // the 500 s winner

        var score = view.Scores.Single(s => s.CompetitorRef == control);
        score.Disqualified.Should().BeFalse();

        // Three rounds at 2 * 500 = 1000 each, no drop (F5J's discard gate
        // needs 5 completed rounds) — untouched by the make-up's presence.
        score.Score.Should().Be(3 * 2m * this.flightTimeByCompetitor[control]);
        score.Score.Should().Be(3000m);
    }

    [Then("^the make-up pilot's two missed rounds are scored at their make-ups' normalised scores, not zeros$")]
    public async Task ThenTheMakeUpPilotsTwoMissedRoundsAreScoredAtTheirMakeUpsNormalisedScores()
    {
        var view = await LeaderboardAsync();
        var score = view.Scores.Single(s => s.CompetitorRef == this.makeUpPilot);
        score.Disqualified.Should().BeFalse();

        // Round 3 hosts the Original (500) and both make-ups (400, 600), normalised to 500 s.
        // Only 400 + 600 + 500 proves both missed slots filled.
        var expected = 1000m * 200m / 500m + 1000m * 300m / 500m + 2m * this.flightTimeByCompetitor[this.makeUpPilot];
        score.Score.Should().Be(expected);
        score.Score.Should().Be(1500m);
    }

    [Then("^the attempt is refused with (.+)$")]
    public async Task ThenTheAttemptIsRefusedWith(string expectedCode)
    {
        this.refusedResponse.Should().NotBeNull();
        this.refusedResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.refusedResponse.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be(expectedCode);
    }

    [Then("^the same pilot's original entry into their own drawn group is accepted$")]
    public async Task ThenTheSamePilotsOriginalEntryIntoTheirOwnDrawnGroupIsAccepted()
    {
        var groups = await ResolveGroupsAsync(1);
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, groups[0].Id, groups[0].CompetitorRefs[0]));

        entryId.Value.Should().NotBe(Guid.Empty);
    }

    [Then("^the re-flying competitor is scored on their re-flight's normalised score$")]
    public async Task ThenTheReflyingCompetitorIsScoredOnTheirReflightsNormalisedScore()
    {
        var view = await LeaderboardAsync();
        var winner = this.flightTimeByCompetitor.MaxBy(kv => kv.Value).Key;

        var score = view.Scores.Single(s => s.CompetitorRef == winner);
        score.Disqualified.Should().BeFalse();

        // F3K.9.6 Replacement: the re-flight's 500 (1000 * 150 / 300) stands over the better 1000.
        score.Score.Should().Be(1000m * 150m / 300m);
        score.Score.Should().Be(500m);
    }

    [Then("^a competitor who did not re-fly keeps their original normalised score$")]
    public async Task ThenACompetitorWhoDidNotReFlyKeepsTheirOriginalNormalisedScore()
    {
        var view = await LeaderboardAsync();
        var winner = this.flightTimeByCompetitor.MaxBy(kv => kv.Value).Key;
        var control = this.flightTimeByCompetitor.Where(kv => kv.Key != winner).MaxBy(kv => kv.Value).Key; // the 270 s pilot

        var score = view.Scores.Single(s => s.CompetitorRef == control);
        score.Disqualified.Should().BeFalse();

        // One round, one normalisation: 1000 * 270 / 300 — the re-flight's
        // presence moved nobody outside the collapse.
        score.Score.Should().Be(1000m * this.flightTimeByCompetitor[control] / 300m);
        score.Score.Should().Be(900m);
    }

    // --------------------------------------------------------------- helpers

    private async Task CreateCompetitionAsync(
        ClassDefinition definition,
        bool isF3K,
        string label,
        int competitorCount,
        int rounds,
        IReadOnlyList<string>? taskRefs,
        decimal firstTime,
        decimal step)
    {
        this.isF3K = isF3K;

        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        // A hyphen-free GUID slug keeps scenarios apart; Person email rejects whitespace.
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"{label} Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, competitorCount))
        {
            var email = $"pilot-makeup-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }

        if (taskRefs is null)
        {
            // F5J is a fixed-sequence phase: the class names its one task, the
            // draw takes no task choice (ClosingACompetitionSteps.cs).
            await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        }
        else
        {
            // F3K is a catalogue-choice phase: the CD names each round's task
            // as part of the draw itself (DrawingACatalogueChoicePhaseSteps.cs).
            await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds, taskRefs));
        }

        // D4: flights require an accepted draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        // Constant time per competitor by group position, so the last position wins. Six or
        // fewer draw one group; 12 draw two with the same spread.
        var groups = await ResolveGroupsAsync(1);
        foreach (var group in groups)
        {
            foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
            {
                this.flightTimeByCompetitor[group.CompetitorRefs[i]] = firstTime + step * i;
            }
        }

        this.makeUpPilot = groups[0].CompetitorRefs[0];
    }

    private async Task FlyRoundAsync(int roundOrdinal, bool skipTheMakeUpPilot)
    {
        var group = await SingleGroupAsync(roundOrdinal);

        foreach (var competitorRef in group.CompetitorRefs)
        {
            if (skipTheMakeUpPilot && competitorRef == this.makeUpPilot)
            {
                continue;
            }

            await CaptureFlightAsync(roundOrdinal, group.Id, competitorRef, this.flightTimeByCompetitor[competitorRef], ReflightRole.Original, null, null);
        }
    }

    /// <summary>
    /// Opens the make-up in the hosting round's group (600 normalised). The hosting round's
    /// Original must already be open, since a live make-up would block its open.
    /// </summary>
    private async Task FlyMakeUpAsync(int hostingRoundOrdinal, int countsForRoundOrdinal)
    {
        var group = await SingleGroupAsync(hostingRoundOrdinal);
        await CaptureFlightAsync(
            hostingRoundOrdinal, group.Id, this.makeUpPilot, 300m,
            ReflightRole.Entitled, countsForRoundOrdinal, $"Round {countsForRoundOrdinal} launch equipment fault");
    }

    /// <summary>The one group drawn into the round's one task-round (6-competitor layouts).</summary>
    private async Task<Group> SingleGroupAsync(int roundOrdinal) =>
        (await ResolveGroupsAsync(roundOrdinal)).Should().ContainSingle().Subject;

    private async Task<IReadOnlyList<Group>> ResolveGroupsAsync(int roundOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);
        return [.. round.TaskRounds.Single().Groups.OrderBy(g => g.Ordinal)];
    }

    private async Task<CompetitionScoreView> LeaderboardAsync() =>
        await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    /// <summary>
    /// Opens an Entry (with any make-up datum) and flight and captures every
    /// metric the class references, so raw == flightTime.
    /// </summary>
    private async Task CaptureFlightAsync(
        int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime,
        ReflightRole role, int? countsForRoundOrdinal, string? reason)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef, role, countsForRoundOrdinal, reason));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        if (this.isF3K)
        {
            await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
            await CaptureAsync(entryId, "landedWithinWindow", MeasuredValue.Of(true));
            await CaptureAsync(entryId, "launchedInWorkingTime", MeasuredValue.Of(true));
        }
        else
        {
            await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
            await CaptureAsync(entryId, "startHeight", MeasuredValue.Of(0m));
            await CaptureAsync(entryId, "overflySeconds", MeasuredValue.Of(0m));
            await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
            await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)
        }
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));
}

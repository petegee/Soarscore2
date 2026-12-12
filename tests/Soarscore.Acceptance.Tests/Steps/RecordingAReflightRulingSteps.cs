// NZ Class M ALES 200 is silent on both reflight slots (NZ.3.12.5 l only grants it).
// raw == flightTime under 600 s with 100 m landings (zero points), so normalised scores are exact.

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
public sealed class RecordingAReflightRulingSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition NzMAles200Definition = Corpus.All.Single(c => c.FileName == "80-nz-m-ales200").Definition;

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];

    /// <summary>The round winner (first member) and the filler (second), in that order.</summary>
    private List<CompetitorId> reflightMembers = [];

    // Populated by the pre-ruling leaderboard request, read by its refusal Then.
    private HttpResponseMessage? leaderboardResponse;

    // Populated by each refusing When step, read by its Then.
    private HttpResponseMessage? refusedRuling;

    // ---------------------------------------------------------------- Given

    [Given(@"^an NZ Class M ALES 200 competition of (\d+) competitors drawn for one round$")]
    public async Task GivenAnNzClassMCompetitionOfCompetitorsDrawnForOneRound(int competitorCount)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(NzMAles200Definition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Reflight Ruling {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, competitorCount))
        {
            var email = $"pilot-ruling-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }

        // NZ Class M leaves groupSize and minNewGroup to the CD: both are bound before use.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/bind-parameter",
            new BindParameter(this.competitionId, "groupSize", MeasuredValue.Of(4m), "The contest director"));
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/bind-parameter",
            new BindParameter(this.competitionId, "minNewGroup", MeasuredValue.Of(2m), "The contest director"));

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, 1));
        // D4: flights require an accepted draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given("^every competitor flies the original group at their seeded pace$")]
    public async Task GivenEveryCompetitorFliesTheOriginalGroupAtTheirSeededPace()
    {
        // Every time divides the 300 s winner exactly, so each normalised score is whole.
        var times = new[] { 300m, 270m, 240m, 210m };

        var originalGroup = await ResolveOriginalGroupAsync();
        foreach (var i in Enumerable.Range(0, originalGroup.CompetitorRefs.Length))
        {
            await CaptureFlightAsync(originalGroup.Id, this.competitors[i], times[i], ReflightRole.Original);
        }
    }

    [Given("^a reflight group holds the round winner and one filler, and both fly again with the winner worse$")]
    public async Task GivenAReflightGroupHoldsTheWinnerAndOneFillerAndBothFlyAgainWithTheWinnerWorse()
    {
        // The winner re-flies 150 s in a 200 s group: 750, worse than their 1000 original.
        await AppendReflightGroupAndFlyAsync(winnerTime: 150m, fillerTime: 200m);
    }

    [Given("^a reflight group holds the round winner and one filler, and both fly again with the winner better$")]
    public async Task GivenAReflightGroupHoldsTheWinnerAndOneFillerAndBothFlyAgainWithTheWinnerBetter()
    {
        // The filler's 150 s normalises to 750, worse than their 900 original, which BetterOf
        // must see past.
        await AppendReflightGroupAndFlyAsync(winnerTime: 200m, fillerTime: 150m);
    }

    // ----------------------------------------------------------------- When

    [When("^the leaderboard is requested$")]
    public async Task WhenTheLeaderboardIsRequested()
    {
        this.leaderboardResponse = await Client.GetAsync(new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute), Xunit.TestContext.Current.CancellationToken);
    }

    [When("^the CD rules the winner's re-flight counts outright and the filler takes the better of their two attempts$")]
    [When("^the CD rules both re-flights by role: Replacement for the winner, BetterOf for the filler$")]
    public async Task WhenTheCdRulesReplacementForWinnerAndBetterOfForFiller()
    {
        await RecordRulingAsync(this.reflightMembers[0], ReflightSelection.Replacement);
        await RecordRulingAsync(this.reflightMembers[1], ReflightSelection.BetterOf);
    }

    [When("^the CD records a BetterOf ruling for the round winner and the filler$")]
    public async Task WhenTheCdRecordsABetterOfRulingForWinnerAndFiller()
    {
        await RecordRulingAsync(this.reflightMembers[0], ReflightSelection.BetterOf);
        await RecordRulingAsync(this.reflightMembers[1], ReflightSelection.BetterOf);
    }

    [When("^the CD supersedes the winner's ruling with Replacement$")]
    public async Task WhenTheCdSupersedesTheWinnersRulingWithReplacement() =>
        await RecordRulingAsync(this.reflightMembers[0], ReflightSelection.Replacement);

    [When("^the CD attempts to record a NotPermitted selection as a ruling$")]
    public async Task WhenTheCdAttemptsToRecordANotPermittedSelectionAsARuling() =>
        this.refusedRuling = await PostRulingRawAsync(this.competitors[0], ReflightSelection.NotPermitted, "No re-flight was ever permitted here");

    [When("^the CD attempts to record a ruling for an unregistered competitor$")]
    public async Task WhenTheCdAttemptsToRecordARulingForAnUnregisteredCompetitor() =>
        this.refusedRuling = await PostRulingRawAsync(CompetitorId.New(), ReflightSelection.Replacement, "Typo protection probe");

    [When("^the CD attempts to record a ruling with a blank reason$")]
    public async Task WhenTheCdAttemptsToRecordARulingWithABlankReason() =>
        this.refusedRuling = await PostRulingRawAsync(this.competitors[0], ReflightSelection.Replacement, "   ");

    // ----------------------------------------------------------------- Then

    [Then("^the leaderboard request is refused with (.+)$")]
    public async Task ThenTheLeaderboardRequestIsRefusedWith(string code)
    {
        this.leaderboardResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var document = System.Text.Json.JsonDocument.Parse(await this.leaderboardResponse.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.GetProperty("title").GetString().Should().Be(code);
    }

    [Then("^the ruling is refused with (.+)$")]
    public async Task ThenTheRulingIsRefusedWith(string code)
    {
        this.refusedRuling.Should().NotBeNull();
        this.refusedRuling!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.refusedRuling.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be(code);
    }

    [Then("^the leaderboard computes$")]
    public async Task ThenTheLeaderboardComputes()
    {
        // A fresh request, not the stored one: the point is that scoring now
        // computes where, before the ruling, it refused.
        var response = await Client.GetAsync(new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute), Xunit.TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Then(@"^the (.+) scores exactly (\d+)$")]
    public async Task ThenTheNamedCompetitorScoresExactly(string who, int expected)
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var competitor = who switch
        {
            "round winner" => this.reflightMembers[0],
            "filler" => this.reflightMembers[1],
            _ => throw new ArgumentException($"Unknown role '{who}'.", nameof(who)),
        };

        var score = view.Scores.Single(s => s.CompetitorRef == competitor);
        score.Disqualified.Should().BeFalse();
        score.Score.Should().Be(expected);
    }

    // --------------------------------------------------------------- helpers

    /// <summary>
    /// Appends the reflight group (winner first — the Entitled role) and
    /// captures both members' re-flights into it.
    /// </summary>
    private async Task AppendReflightGroupAndFlyAsync(decimal winnerTime, decimal fillerTime)
    {
        _ = await ResolveOriginalGroupAsync();

        this.reflightMembers = [this.competitors[0], this.competitors[1]];
        var reflightGroupId = await ApiClient.PostCommandAsync<GroupId>(
            Client,
            "/append-reflight-group",
            new AppendReflightGroup(this.competitionId, 0, 1, 1, this.reflightMembers, "Mid-air collision"));

        // Both entries open against the reflight group: normalisation is per group.
        await CaptureFlightAsync(reflightGroupId, this.reflightMembers[0], winnerTime, ReflightRole.Entitled);
        await CaptureFlightAsync(reflightGroupId, this.reflightMembers[1], fillerTime, ReflightRole.Filler);
    }

    private async Task RecordRulingAsync(CompetitorId competitor, ReflightSelection selection)
    {
        var response = await PostRulingRawAsync(
            competitor, selection, $"Timing failure unresolved by the rulebook ({Guid.NewGuid():N})");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> PostRulingRawAsync(
        CompetitorId competitor, ReflightSelection selection, string reason) =>
        ApiClient.PostCommandRawAsync(
            Client,
            "/record-reflight-ruling",
            new RecordReflightRuling(this.competitionId, 0, 1, 1, competitor, selection, reason, "the contest director"));

    private async Task<Group> ResolveOriginalGroupAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == 1).TaskRounds.Single().Groups.Single(g => g.Ordinal == 1);
    }

    /// <summary>
    /// Opens an entry (with the role) and flight and captures every task D metric:
    /// raw == flightTime below 600 s, landing past the table scores zero.
    /// </summary>
    private async Task CaptureFlightAsync(GroupId groupRef, CompetitorId competitorRef, decimal flightTime, ReflightRole role)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, groupRef, competitorRef, role));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m));
        await CaptureAsync(entryId, "damagedAndNotSafelyFlyable", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "landedWithin75m", MeasuredValue.Of(true));
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));
}

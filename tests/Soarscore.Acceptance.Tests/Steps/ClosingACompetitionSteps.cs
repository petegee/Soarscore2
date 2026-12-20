// F5J: MinPerGroup 6 draws a 6-pilot field as one group; 5.5.11.5 a needs 4 rounds minimum.
// Flight times (250..500, constant per pilot, rest zero) make each round score 2 * flightTime.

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
public sealed class ClosingACompetitionSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private CompetitionId competitionId;

    /// <summary>Flight time == raw score, constant per competitor across rounds (this file's header).</summary>
    private readonly Dictionary<CompetitorId, decimal> flightTimeByCompetitor = [];

    /// <summary>The one competitor deliberately left unflown, so a late score has somewhere to arrive from.</summary>
    private CompetitorId latecomer;

    private HttpResponseMessage? refusedResponse;

    // ---------------------------------------------------------------- Given

    [Given(@"^an F5J competition is under way, with (\d+) competitors and (\d+) drawn rounds$")]
    public async Task GivenAnF5JCompetitionIsUnderWay(int competitorCount, int rounds)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        // Pilot emails reject whitespace, so a hyphen-free GUID slug keeps scenarios apart.
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Closing Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, competitorCount))
        {
            var email = $"pilot-closing-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        // D4: "under way" means accepted — the scenario closes a flown competition.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        // Asserted rather than assumed: normalisation is per group, so a two-group draw
        // would quietly change every expected value.
        var group = await ResolveGroupAsync(roundOrdinal: 1);
        group.CompetitorRefs.Should().HaveCount(competitorCount);

        foreach (var i in Enumerable.Range(0, group.CompetitorRefs.Length))
        {
            this.flightTimeByCompetitor[group.CompetitorRefs[i]] = 250m + i * 50m; // 250 .. 500, winner 500
        }
    }

    [Given(@"^every competitor but one has flown round (\d+)$")]
    public async Task GivenEveryCompetitorButOneHasFlownRound(int roundOrdinal)
    {
        var group = await ResolveGroupAsync(roundOrdinal);

        // The latecomer is the fastest (500), so their late score changes the group's winner.
        this.latecomer = this.flightTimeByCompetitor.MaxBy(kv => kv.Value).Key;

        foreach (var competitorRef in group.CompetitorRefs.Where(c => c != this.latecomer))
        {
            await CaptureFlightAsync(roundOrdinal, group.Id, competitorRef, this.flightTimeByCompetitor[competitorRef]);
        }
    }

    [Given("^every competitor has flown rounds 1 and 2$")]
    public async Task GivenEveryCompetitorHasFlownRounds1And2()
    {
        await FlyRoundAsync(1);
        await FlyRoundAsync(2);
    }

    [Given(@"^every competitor has flown all (\d+) rounds$")]
    public async Task GivenEveryCompetitorHasFlownAllRounds(int rounds)
    {
        foreach (var roundOrdinal in Enumerable.Range(1, rounds - 1 + 1))
        {
            await FlyRoundAsync(roundOrdinal);
        }
    }

    [Given(@"^the contest director closes round (\d+)$")]
    [When(@"^the contest director closes round (\d+)$")]
    public async Task CloseRound(int roundOrdinal) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/complete-task-round", new CompleteTaskRound(this.competitionId, 0, roundOrdinal, 1));

    [Given("^the contest director closes rounds 1, 2 and 3$")]
    public async Task GivenTheContestDirectorClosesRounds1To3()
    {
        foreach (var roundOrdinal in new[] { 1, 2, 3 })
        {
            await CloseRound(roundOrdinal);
        }
    }

    [Given(@"^the contest director closes all (\d+) rounds$")]
    public async Task GivenTheContestDirectorClosesAllRounds(int rounds)
    {
        foreach (var roundOrdinal in Enumerable.Range(1, rounds - 1 + 1))
        {
            await CloseRound(roundOrdinal);
        }
    }

    /// <summary>
    /// All of round 2's scores arrive before any of round 1's: nothing in the write
    /// model may depend on capture order.
    /// </summary>
    [When("^every competitor flies rounds 1 and 2, and round 2's scores are all entered before round 1's$")]
    public async Task WhenRound2ScoresAreEnteredBeforeRound1S()
    {
        await FlyRoundAsync(2);
        await FlyRoundAsync(1);
    }

    [When(@"^the contest director reopens round (\d+) and the late score is entered$")]
    public async Task WhenTheContestDirectorReopensRoundAndTheLateScoreIsEntered(int roundOrdinal)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/reopen-task-round",
            new ReopenTaskRound(this.competitionId, 0, roundOrdinal, 1, "A late score arrived from the timing sheet"));

        var group = await ResolveGroupAsync(roundOrdinal);
        await CaptureFlightAsync(roundOrdinal, group.Id, this.latecomer, this.flightTimeByCompetitor[this.latecomer]);
    }

    [When(@"^the contest director annuls round (\d+)$")]
    public async Task WhenTheContestDirectorAnnulsRound(int roundOrdinal) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/annul-task-round",
            new AnnulTaskRound(this.competitionId, 0, roundOrdinal, 1, "The winch failed part-way through the group"));

    [When("^the contest director tries to finalise the competition$")]
    public async Task WhenTheContestDirectorTriesToFinaliseTheCompetition() =>
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane"));

    [When(@"^the contest director tries to finalise the competition because ""(.*)""$")]
    public async Task WhenTheContestDirectorTriesToFinaliseBecause(string reason) =>
        this.refusedResponse = await ApiClient.PostCommandRawAsync(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane", reason));

    [When(@"^the contest director finalises the competition because ""(.*)""$")]
    public async Task WhenTheContestDirectorFinalisesBecause(string reason) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane", reason));

    [When("^the contest director finalises the competition$")]
    public async Task WhenTheContestDirectorFinalisesTheCompetition() =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "CD Jane"));

    // ----------------------------------------------------------------- Then

    [Then("^every score is accepted, and the leaderboard counts both rounds for everyone$")]
    public async Task ThenEveryScoreIsAcceptedAndBothRoundsCount()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Should().HaveCount(this.flightTimeByCompetitor.Count);

        foreach (var score in view.Scores)
        {
            // Two rounds of 2 * flight time, no drop: a lost out-of-order round would halve this.
            score.Disqualified.Should().BeFalse();
            score.Score.Should().Be(2 * 2m * this.flightTimeByCompetitor[score.CompetitorRef]);
        }
    }

    [Then(@"^the last competitor's round (\d+) score is refused because the round is closed$")]
    public async Task ThenTheLastCompetitorsScoreIsRefused(int roundOrdinal)
    {
        var group = await ResolveGroupAsync(roundOrdinal);
        var response = await ApiClient.PostCommandRawAsync(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, group.Id, this.latecomer));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be("openEntry.taskRoundClosed");
    }

    [Then("^the late score is accepted and counts towards the leaderboard$")]
    public async Task ThenTheLateScoreIsAcceptedAndCounts()
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Should().HaveCount(this.flightTimeByCompetitor.Count);

        // The latecomer's longest flight wins the group on 1000, though entered after the
        // round was closed and reopened.
        var late = view.Scores.Single(s => s.CompetitorRef == this.latecomer);
        late.Disqualified.Should().BeFalse();
        late.Score.Should().Be(1000m);

        foreach (var score in view.Scores)
        {
            score.Score.Should().Be(1000m * this.flightTimeByCompetitor[score.CompetitorRef] / this.flightTimeByCompetitor[this.latecomer]);
        }
    }

    [Then(@"^the leaderboard scores every competitor on round (\d+) alone$")]
    public async Task ThenTheLeaderboardScoresEveryCompetitorOnRoundAlone(int roundOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Scores.Should().HaveCount(this.flightTimeByCompetitor.Count);

        foreach (var score in view.Scores)
        {
            // One round, not two: the annulled round's flights are recorded but contribute nothing.
            var oneRound = 2m * this.flightTimeByCompetitor[score.CompetitorRef];
            score.Score.Should().Be(oneRound);
            score.Score.Should().NotBe(2 * oneRound);
        }
    }

    [Then("^finalisation is refused because the class requires more rounds flown to a result$")]
    public async Task ThenFinalisationIsRefusedForTooFewRounds()
    {
        this.refusedResponse.Should().NotBeNull();
        this.refusedResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.refusedResponse.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be("finalise.notEnoughRounds");

        // F5J 5.5.11.5 a: a minimum of four rounds, read from the class definition, not the core.
        problem.Detail.Should().Contain("3 round(s) flown to a result");
        problem.Detail.Should().Contain("requires 4");
    }

    [Then("^finalisation is refused because the reason is not needed when the class minimum was met$")]
    public async Task ThenFinalisationIsRefusedBecauseTheReasonIsNotNeeded() =>
        await AssertRefusedAsync("finalise.reasonNotNeeded");

    [Then("^finalisation is refused because no round has been flown to a result$")]
    public async Task ThenFinalisationIsRefusedBecauseNoRoundHasBeenFlown()
    {
        var problem = await AssertRefusedAsync("finalise.notEnoughRounds");
        problem.Detail.Should().Contain("0 round(s) flown to a result");
    }

    [Then(@"^the competition is declared below the class minimum because ""(.*)"", with 3 of the 4 required rounds flown$")]
    public async Task ThenTheCompetitionIsDeclaredBelowTheClassMinimum(string reason)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var finalisation = view.Competition.Finalisations.Should().ContainSingle().Subject;

        finalisation.BelowMinimumReason.Should().Be(reason);
        var unmet = finalisation.UnmetMinima.Should().ContainSingle().Subject;
        unmet.Minimum.Should().Be(ValidityMinimum.MinRounds);
        unmet.Required.Should().Be(4m);
        unmet.Achieved.Should().Be(3);
    }

    [Then("^the declared results match the leaderboard, competitor for competitor$")]
    public async Task ThenTheDeclaredResultsMatchTheLeaderboard()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var finalisation = view.Competition.Finalisations.Should().ContainSingle().Subject;

        finalisation.By.Should().Be("CD Jane");
        finalisation.Revision.Should().Be(1);
        finalisation.DeclaredResults.Should().HaveCount(this.flightTimeByCompetitor.Count);

        var leaderboard = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        foreach (var declared in finalisation.DeclaredResults)
        {
            var derived = leaderboard.Scores.Single(s => s.CompetitorRef == declared.CompetitorRef);
            declared.Aggregate.Should().Be(derived.Score);
            declared.Placing.Should().Be(derived.Placing);
        }

        // Four rounds at 2 * flight time each, no drop (F5J's gate needs 5).
        foreach (var declared in finalisation.DeclaredResults)
        {
            declared.Aggregate.Should().Be(4 * 2m * this.flightTimeByCompetitor[declared.CompetitorRef]);
        }
    }

    [Then("^the competition is listed as finalised$")]
    public async Task ThenTheCompetitionIsListedAsFinalised()
    {
        var rows = await ApiClient.GetAsync<List<CompetitionSummary>>(Client, new Uri("/competitions", UriKind.RelativeOrAbsolute));
        rows.Single(c => c.Id == this.competitionId).State.Should().Be("finalised");
    }

    // --------------------------------------------------------------- helpers

    private async Task<ProblemDetails> AssertRefusedAsync(string code)
    {
        this.refusedResponse.Should().NotBeNull();
        this.refusedResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.refusedResponse.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be(code);
        return problem;
    }

    /// <summary>The one group drawn into the round's one task-round — see this file's header.</summary>
    private async Task<Group> ResolveGroupAsync(int roundOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);
        return round.TaskRounds.Single().Groups.Single();
    }

    private async Task FlyRoundAsync(int roundOrdinal)
    {
        var group = await ResolveGroupAsync(roundOrdinal);

        foreach (var competitorRef in group.CompetitorRefs)
        {
            await CaptureFlightAsync(roundOrdinal, group.Id, competitorRef, this.flightTimeByCompetitor[competitorRef]);
        }
    }

    /// <summary>
    /// Opens an entry and flight and captures every task D metric; all but flightTime
    /// contribute zero, so raw == flightTime.
    /// </summary>
    private async Task CaptureFlightAsync(int roundOrdinal, GroupId groupRef, CompetitorId competitorRef, decimal flightTime)
    {
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupRef, competitorRef));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync(entryId, "startHeight", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "overflySeconds", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));
}

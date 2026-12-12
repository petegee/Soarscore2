// Step text differs from other bindings to avoid ambiguity. The codes' capital-N "NotFound"
// maps to 400, not 404, so the stable code is asserted, not the status.

using System.Net;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ScoringRefusalErrorsSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private CompetitionId competitionId;
    private HttpResponseMessage? lastResponse;

    // -------------------------------------------------------------- Given

    [Given(@"^an F5J competition is drawn and accepted over (\d+) rounds with (\d+) competitors$")]
    public async Task GivenAnF5JCompetitionIsDrawnAndAccepted(int rounds, int competitorCount)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Refusal Acceptance {slug}", "Taupo", new DateOnly(2026, 8, 24), new DateOnly(2026, 8, 25), contentHash));

        foreach (var i in Enumerable.Range(0, competitorCount))
        {
            var email = $"pilot-refusal-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    // --------------------------------------------------------------- When

    [When("^the contest director scores a task round for a round that was never drawn$")]
    public async Task WhenTheContestDirectorScoresARoundThatWasNeverDrawn() =>
        this.lastResponse = await Client.GetAsync(
            new Uri(
                $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=9&taskRoundOrdinal=1",
                UriKind.RelativeOrAbsolute),
            Xunit.TestContext.Current.CancellationToken);

    [When("^the contest director scores a task round with a group that is not drawn into it$")]
    public async Task WhenTheContestDirectorScoresWithAGroupNotDrawnIntoIt() =>
        this.lastResponse = await Client.GetAsync(
            new Uri(
                $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1&groupRef={Guid.NewGuid()}",
                UriKind.RelativeOrAbsolute),
            Xunit.TestContext.Current.CancellationToken);

    [When("^the contest director asks what is recorded for a task round that was never drawn$")]
    public async Task WhenTheContestDirectorAsksWhatIsRecordedForARoundThatWasNeverDrawn() =>
        this.lastResponse = await Client.GetAsync(
            new Uri(
                $"/task-round-recording?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=9&taskRoundOrdinal=1",
                UriKind.RelativeOrAbsolute),
            Xunit.TestContext.Current.CancellationToken);

    [When("^the contest director asks what is recorded for a group that is not drawn into the round$")]
    public async Task WhenTheContestDirectorAsksWhatIsRecordedForAGroupNotDrawnIntoTheRound() =>
        this.lastResponse = await Client.GetAsync(
            new Uri(
                $"/task-round-recording?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1&groupRef={Guid.NewGuid()}",
                UriKind.RelativeOrAbsolute),
            Xunit.TestContext.Current.CancellationToken);

    // --------------------------------------------------------------- Then

    [Then(@"^the response is 400 refusing with ([\w.]+)$")]
    public async Task ThenTheResponseIs400RefusingWith(string code)
    {
        this.lastResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthApi.ProblemTitleAsync(this.lastResponse)).Should().Be(code);
    }
}

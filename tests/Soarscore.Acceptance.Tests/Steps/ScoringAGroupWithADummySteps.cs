using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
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
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ScoringAGroupWithADummySteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private CompetitionId competitionId;
    private Group pair = default!;
    private Group shortGroup = default!;
    private CompetitorId lonePilot;
    private CompetitorId dummyFlyer;
    private CompetitorId otherPairPilot;
    private string dummyLabel = default!;

    [Given(@"^a scored competition of (\d+) pilots drawn in groups of (\d+) with a dummy picked from the field$")]
    public async Task GivenAScoredCompetitionDrawnWithADummyPickedFromTheField(int count, int size)
    {
        var definition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition($"Dummy Scoring {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));
        for (var i = 0; i < count; i++)
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person",
                new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = $"pilot-dummy-scoring-{slug}-{i}@example.com" }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, 1, null, size, null, DummySetting.Drawn));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

        var groups = (await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute)))
            .Competition.Phases.Single().Rounds.Single().TaskRounds.Single().Groups;
        this.shortGroup = groups.Single(g => !g.Dummies.IsDefaultOrEmpty);
        this.pair = groups.Single(g => g.Dummies.IsDefaultOrEmpty);
        this.lonePilot = this.shortGroup.CompetitorRefs.Single();
        this.dummyLabel = this.shortGroup.Dummies.Single().Label;
        this.dummyFlyer = this.shortGroup.Dummies.Single().Flyer!.Value;
        this.otherPairPilot = this.pair.CompetitorRefs.Single(p => p != this.dummyFlyer);
    }

    [When(@"^the pair fly (\d+) and (\d+) seconds, the lone pilot flies (\d+) seconds and the dummy flies (\d+) seconds$")]
    public async Task WhenEveryoneFlies(int flyerTime, int otherTime, int loneTime, int dummyTime)
    {
        await FlyPairAndLoneAsync(flyerTime, otherTime, loneTime);
        await FlyDummyAsync(dummyTime);
    }

    [When(@"^the pair fly (\d+) and (\d+) seconds and the lone pilot flies (\d+) seconds$")]
    public async Task WhenOnlyTheRealPilotsFly(int flyerTime, int otherTime, int loneTime) =>
        await FlyPairAndLoneAsync(flyerTime, otherTime, loneTime);

    [When(@"^the dummy flies (\d+) seconds$")]
    public async Task WhenTheDummyFlies(int dummyTime) => await FlyDummyAsync(dummyTime);

    [Then(@"^the lone pilot scores (\d+) in the group read out$")]
    public async Task ThenTheLonePilotScoresInTheGroupReadOut(decimal expected) =>
        (await ShortGroupViewAsync()).Results.Single(r => r.CompetitorRef == this.lonePilot && !r.ReferenceOnly)
            .RawScore.Should().Be(expected);

    [Then(@"^the dummy shows (\d+) raw and (\d+) normalised$")]
    public async Task ThenTheDummyShowsRawAndNormalised(decimal raw, decimal normalised)
    {
        var row = (await ShortGroupViewAsync()).Results.Single(r => r.ReferenceOnly);
        (row.PreNormalisationScore, row.RawScore).Should().Be((raw, normalised));
    }

    [Then(@"^the group is flagged as awaiting its dummy and the lone pilot scores (\d+)$")]
    public async Task ThenTheGroupIsFlaggedAsAwaitingItsDummy(decimal expected)
    {
        var view = await ShortGroupViewAsync();
        view.AwaitingDummy.Should().BeTrue();
        view.Results.Single(r => r.CompetitorRef == this.lonePilot && !r.ReferenceOnly).RawScore.Should().Be(expected);
    }

    [Then(@"^the group is no longer flagged and the lone pilot scores (\d+) in the group read out$")]
    public async Task ThenTheGroupIsNoLongerFlagged(decimal expected)
    {
        var view = await ShortGroupViewAsync();
        view.AwaitingDummy.Should().BeFalse();
        view.Results.Single(r => r.CompetitorRef == this.lonePilot && !r.ReferenceOnly).RawScore.Should().Be(expected);
    }

    [Then(@"^the group read out shows ""(.*)"" as reference only with (\d+) raw and (\d+) normalised, naming no pilot$")]
    public async Task ThenTheGroupReadOutShowsTheDummyAsReferenceOnly(string label, decimal raw, decimal normalised)
    {
        var row = (await ShortGroupViewAsync()).Results.Single(r => r.ReferenceOnly);
        row.Label.Should().Be(label);
        (row.PreNormalisationScore, row.RawScore).Should().Be((raw, normalised));
        row.CompetitorRef.Should().NotBe(this.dummyFlyer, "a dummy never names the pilot who flew it");
    }

    [Then(@"^the standings list exactly the (\d+) pilots$")]
    public async Task ThenTheStandingsListExactlyThePilots(int count)
    {
        var scores = (await StandingsAsync()).Scores;
        scores.Should().HaveCount(count);
        scores.Should().OnlyContain(s => s.Placing != null);
    }

    [Then(@"^the pilot who flew the dummy has only their own flight's (\d+) in their total$")]
    public async Task ThenThePilotWhoFlewTheDummyHasOnlyTheirOwnFlight(decimal expected) =>
        (await StandingsAsync()).Scores.Single(s => s.CompetitorRef == this.dummyFlyer).Score.Should().Be(expected);

    private async Task FlyPairAndLoneAsync(int flyerTime, int otherTime, int loneTime)
    {
        await FlyAsync(this.competitionId, this.pair.Id, this.dummyFlyer, flyerTime, null);
        await FlyAsync(this.competitionId, this.pair.Id, this.otherPairPilot, otherTime, null);
        await FlyAsync(this.competitionId, this.shortGroup.Id, this.lonePilot, loneTime, null);
    }

    private async Task FlyDummyAsync(int seconds) =>
        await FlyAsync(this.competitionId, this.shortGroup.Id, this.dummyFlyer, seconds, this.dummyLabel);

    private async Task<GroupScoreView> ShortGroupViewAsync()
    {
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1";
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
        return views.Single(v => v.GroupRef == this.shortGroup.Id);
    }

    private async Task<CompetitionScoreView> StandingsAsync() =>
        await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    // F5J's other metrics are fixed to values that add nothing, so the raw score is the flight time.
    private static async Task FlyAsync(CompetitionId competition, GroupId group, CompetitorId pilot, int seconds, string? dummyLabel)
    {
        var entry = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(competition, 0, 1, 1, group, pilot, DummyLabel: dummyLabel));
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entry));
        await CaptureAsync(entry, "flightTime", MeasuredValue.Of((decimal)seconds));
        await CaptureAsync(entry, "startHeight", MeasuredValue.Of(0m));
        await CaptureAsync(entry, "overflySeconds", MeasuredValue.Of(0m));
        await CaptureAsync(entry, "touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync(entry, "landingDistance", MeasuredValue.Of(100m));
    }

    private static async Task CaptureAsync(EntryId entry, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/capture-measurement", new CaptureMeasurement(entry, 1, metric, value));
}

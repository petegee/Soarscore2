using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class DrawingADummySteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private CompetitionId competitionId;
    private CompetitorId pilotFlyingTheOpenDummy;
    private (CompetitorId OddPilot, DummySlot Dummy) firstDraw;

    [Given(@"^a competition for the dummy draw with (\d+) registered pilots$")]
    public async Task GivenACompetitionForTheDummyDrawWithRegisteredPilots(int count)
    {
        var definition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition($"Dummy Draw {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));
        foreach (var i in Enumerable.Range(0, count))
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person",
                new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = $"pilot-dummy-draw-{slug}-{i}@example.com" }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [Given(@"^the Organiser has drawn one round in groups of (\d+) with dummies picked from the field$")]
    [When(@"^the Organiser draws one round in groups of (\d+) with dummies picked from the field$")]
    public async Task WhenTheOrganiserDrawsOneRoundWithDummiesPickedFromTheField(int size) =>
        await DrawAsync(size, DummySetting.Drawn);

    [Given(@"^the Organiser has drawn one round in groups of (\d+) with the dummies left open and accepted the draw$")]
    public async Task GivenTheOrganiserHasDrawnOneRoundWithTheDummiesLeftOpenAndAcceptedTheDraw(int size)
    {
        await DrawAsync(size, DummySetting.Open);
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [When("^the Organiser rejects that draw and draws it again the same way$")]
    public async Task WhenTheOrganiserRejectsThatDrawAndDrawsItAgainTheSameWay()
    {
        var first = await ShortGroupAsync();
        this.firstDraw = (first.CompetitorRefs.Single(), first.Dummies.Single());
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/reject-draw", new RejectDraw(this.competitionId, "check the draw repeats"));
        await DrawAsync(2, DummySetting.Drawn);
    }

    [When(@"^the Contest Director names a pilot who is free to fly ""(.*)""$")]
    public async Task WhenTheContestDirectorNamesAPilotWhoIsFreeToFly(string label)
    {
        var shortGroup = await ShortGroupAsync();
        var pilots = (await CompetitionAsync()).Competitors.Select(c => c.Id).ToList();
        this.pilotFlyingTheOpenDummy = pilots.First(p => !shortGroup.CompetitorRefs.Contains(p));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, shortGroup.Id, this.pilotFlyingTheOpenDummy, DummyLabel: label));
    }

    [Then(@"^the round is two groups of two and one group of one pilot with ""(.*)""$")]
    public async Task ThenTheRoundIsTwoGroupsOfTwoAndOneGroupOfOnePilotWith(string label) =>
        await AssertShapeAsync([1, 2, 2], label);

    [Then(@"^the round is three groups of three and one group of one pilot with ""(.*)"" and ""(.*)""$")]
    public async Task ThenTheRoundIsThreeGroupsOfThreeAndOneGroupOfOnePilotWith(string first, string second) =>
        await AssertShapeAsync([1, 3, 3, 3], first, second);

    [Then("^the round is three groups of two and no group has a dummy$")]
    public async Task ThenTheRoundIsThreeGroupsOfTwoAndNoGroupHasADummy()
    {
        var groups = (await RoundGroupsAsync());
        groups.Select(g => g.CompetitorRefs.Length).Should().Equal(2, 2, 2);
        groups.Should().OnlyContain(g => g.Dummies.IsDefaultOrEmpty);
    }

    [Then(@"^""(.*)"" is flown by a pilot who is not in that group$")]
    public async Task ThenIsFlownByAPilotWhoIsNotInThatGroup(string label)
    {
        var group = await ShortGroupAsync();
        var flyer = group.Dummies.Single(d => d.Label == label).Flyer;
        flyer.Should().NotBeNull();
        group.CompetitorRefs.Should().NotContain(flyer.Value);
    }

    [Then("^the two dummies are flown by two different pilots, neither in that group$")]
    public async Task ThenTheTwoDummiesAreFlownByTwoDifferentPilotsNeitherInThatGroup()
    {
        var group = await ShortGroupAsync();
        var flyers = group.Dummies.Select(d => d.Flyer).ToList();
        flyers.Should().OnlyContain(f => f != null);
        flyers.Distinct().Should().HaveCount(2);
        group.CompetitorRefs.Should().NotIntersectWith(flyers.Select(f => f!.Value));
    }

    [Then("^the odd pilot, the dummy and the pilot who flies it are the same as before$")]
    public async Task ThenTheOddPilotTheDummyAndThePilotWhoFliesItAreTheSameAsBefore()
    {
        var again = await ShortGroupAsync();
        again.CompetitorRefs.Single().Should().Be(this.firstDraw.OddPilot);
        again.Dummies.Single().Should().Be(this.firstDraw.Dummy);
    }

    [Then(@"^""(.*)"" was open in the draw, naming no pilot$")]
    public async Task ThenWasOpenInTheDrawNamingNoPilot(string label) =>
        (await ShortGroupAsync()).Dummies.Single(d => d.Label == label).Flyer.Should().BeNull();

    [Then(@"^the event log records that this pilot flew ""(.*)""$")]
    public async Task ThenTheEventLogRecordsThatThisPilotFlew(string label)
    {
        var log = await ApiClient.GetAsync<CompetitionEventLogView>(
            Client, new Uri($"/competition-event-log?id={this.competitionId.Value}&includePayload=true", UriKind.RelativeOrAbsolute));
        var opened = log.Streams.Where(s => s.Kind == "entry").SelectMany(s => s.Events)
            .Where(e => e.Name == "entryOpened").Select(e => e.Payload!.Value).ToList();
        opened.Should().Contain(p => IsDummyEntry(p, label, this.pilotFlyingTheOpenDummy));
    }

    private static bool IsDummyEntry(JsonElement payload, string label, CompetitorId flyer) =>
        payload.TryGetProperty("dummyLabel", out var dummyLabel) && dummyLabel.GetString() == label
        && payload.GetProperty("competitorRef").GetProperty("value").GetGuid() == flyer.Value;

    private async Task DrawAsync(int size, DummySetting setting) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, 1, null, size, null, setting));

    private async Task<Competition> CompetitionAsync() =>
        (await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute))).Competition;

    private async Task<IReadOnlyList<Group>> RoundGroupsAsync() =>
        (await CompetitionAsync()).Phases.Single().Rounds.Single().TaskRounds.Single().Groups;

    private async Task<Group> ShortGroupAsync() =>
        (await RoundGroupsAsync()).Single(g => !g.Dummies.IsDefaultOrEmpty);

    private async Task AssertShapeAsync(int[] sizes, params string[] labels)
    {
        var groups = await RoundGroupsAsync();
        groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(sizes);
        var shortGroup = groups.Single(g => !g.Dummies.IsDefaultOrEmpty);
        shortGroup.CompetitorRefs.Should().ContainSingle();
        shortGroup.Dummies.Select(d => d.Label).Should().Equal(labels);
    }
}

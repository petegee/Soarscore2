// Step definitions for Features/PilotGroups.feature: the organiser keeps a
// named subset of known pilots once, adds and removes members over HTTP, and
// builds a competition field *from* it — issuing the existing POST
// /register-competitor once per chosen member — then GET /competition shows
// exactly those persons, numbered, and the test asserts the competition
// payload contains no group reference (the engine-agnostic pin). A
// competitor's group commands are refused and their GET /pilot-groups shows
// none of the organiser's groups (owner isolation over HTTP). Runs in mock
// mode (AuthAcceptanceFixture/AuthApi, the shipped enforcement path); no
// capture-path step appears anywhere in the feature (NFR-4 holds by absence).
//
// Every step drives real HTTP against the real Soarscore.Api; a
// self-contained [Binding] class with its own step phrasings, because
// Reqnroll binds regexes assembly-wide and a shared regex across two classes
// is an ambiguous match. Each scenario mints its own slug so scenarios
// sharing one database never collide (the ScoringTeamsSteps precedent);
// person emails stay unique system-wide (the people unique index).

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class PilotGroupsSteps
{
    private static string PeteToken => TestJwt.ForPerson(AuthActors.Organiser);

    private static string TamaToken => TestJwt.ForPerson(AuthActors.Competitor);

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private string slug = Guid.NewGuid().ToString("N");

    private readonly List<PersonId> pilots = [];

    private PilotGroupId groupId;

    private PilotGroupId group2Id;

    private CompetitionId competitionId;

    // Groups this scenario created, so the shared store never carries one
    // scenario's groups into the next (see the AfterScenario hook below).
    private readonly List<PilotGroupId> createdGroups = [];

    private HttpResponseMessage? response;

    // ---------------------------------------------------------------- Given

    [Given("^Pete has registered three pilots$")]
    public async Task GivenPeteHasRegisteredThreePilots()
    {
        this.slug = Guid.NewGuid().ToString("N");
        this.pilots.Clear();

        foreach (var i in Enumerable.Range(0, 3))
        {
            var email = $"pilot-groups-{this.slug}-{i}@example.com".ToLowerInvariant();
            var personId = await AuthApi.PostCommandAsync<PersonId>(
                PeteToken, "/register-person",
                new RegisterPerson($"Pilot Groups {i + 1}", new ContactDetails { Email = email }, null));
            this.pilots.Add(personId);
        }
    }

    // ----------------------------------------------------------------- When

    [When(@"^Pete creates the ""NZ pilots"" group naming two of them$")]
    public async Task WhenPeteCreatesTheGroupNamingTwoOfThem()
    {
        this.groupId = await AuthApi.PostCommandAsync<PilotGroupId>(
            PeteToken, "/create-pilot-group",
            new CreatePilotGroup($"NZ pilots {this.slug}", [this.pilots[0], this.pilots[1]]));
        this.createdGroups.Add(this.groupId);
    }

    [When("^Pete creates a second group with the same name$")]
    public async Task WhenPeteCreatesASecondGroupWithTheSameName() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/create-pilot-group",
            new CreatePilotGroup($"NZ pilots {this.slug}", []));

    [When("^Pete adds an unregistered person to the group$")]
    public async Task WhenPeteAddsAnUnregisteredPersonToTheGroup() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/add-pilot-group-member",
            new AddPilotGroupMember(this.groupId, PersonId.New()));

    [When("^Pete adds a member who is already in the group$")]
    public async Task WhenPeteAddsAMemberWhoIsAlreadyInTheGroup() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/add-pilot-group-member",
            new AddPilotGroupMember(this.groupId, this.pilots[0]));

    [When("^Pete removes a person who is not a member of the group$")]
    public async Task WhenPeteRemovesAPersonWhoIsNotAMemberOfTheGroup() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/remove-pilot-group-member",
            new RemovePilotGroupMember(this.groupId, this.pilots[2]));

    [When("^Pete adds the third pilot to the group$")]
    public async Task WhenPeteAddsTheThirdPilotToTheGroup() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/add-pilot-group-member",
            new AddPilotGroupMember(this.groupId, this.pilots[2]));

    [When("^Pete removes the second pilot from the group$")]
    public async Task WhenPeteRemovesTheSecondPilotFromTheGroup() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/remove-pilot-group-member",
            new RemovePilotGroupMember(this.groupId, this.pilots[1]));

    [When("^Tama creates a group of his own$")]
    public async Task WhenTamaCreatesAGroupOfHisOwn()
    {
        // A competitor's create is refused by OrganiserPolicy before any
        // handler runs — nothing is captured; the response is the refusal.
        this.response = await AuthApi.PostAsync(
            TamaToken, "/create-pilot-group",
            new CreatePilotGroup($"Tama's short list {this.slug}", []));
    }

    [When("^Tama renames Pete's group$")]
    public async Task WhenTamaRenamesPetesGroup() =>
        this.response = await AuthApi.PostAsync(
            TamaToken, "/rename-pilot-group",
            new RenamePilotGroup(this.groupId, $"Tama's rename {this.slug}"));

    [When(@"^Pete creates a second group named ""Canterbury pilots""$")]
    public async Task WhenPeteCreatesASecondGroupNamedCanterburyPilots()
    {
        this.group2Id = await AuthApi.PostCommandAsync<PilotGroupId>(
            PeteToken, "/create-pilot-group",
            new CreatePilotGroup($"Canterbury pilots {this.slug}", []));
        this.createdGroups.Add(this.group2Id);
    }

    [When("^Pete renames the first group onto the second group's name$")]
    public async Task WhenPeteRenamesTheFirstGroupOntoTheSecondGroupsName() =>
        this.response = await AuthApi.PostAsync(
            PeteToken, "/rename-pilot-group",
            new RenamePilotGroup(this.groupId, $"Canterbury pilots {this.slug}"));

    [When(@"^Pete renames the group to ""Canterbury pilots""$")]
    public async Task WhenPeteRenamesTheGroup()
    {
        this.response = await AuthApi.PostAsync(
            PeteToken, "/rename-pilot-group",
            new RenamePilotGroup(this.groupId, $"Canterbury pilots {this.slug}"));
        this.response.EnsureSuccessStatusCode();
    }

    [When("^Pete builds an F5J competition field from the group$")]
    public async Task WhenPeteBuildsAnF5JCompetitionFieldFromTheGroup()
    {
        var contentHash = await AuthApi.PostCommandAsync<string>(
            PeteToken, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        this.competitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            PeteToken,
            "/create-competition",
            new CreateCompetition(
                $"Pilot Groups Cup {this.slug}", "Taupo",
                new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12),
                contentHash));

        // The picker client reads the group's members back from the API (the
        // same GET /pilot-group the picker UI would call) and fans out over
        // the existing RegisterCompetitor — one person, one command, with its
        // own existence + duplicate checks intact — no bulk command. The
        // scenario has renamed the group, so what comes back is the API's
        // view, not this scenario's local pilot list.
        var view = await AuthApi.ReadAsync<PilotGroupView>(
            await AuthApi.GetAsync(PeteToken, new Uri($"/pilot-group?id={this.groupId.Value}", UriKind.RelativeOrAbsolute)));

        foreach (var member in view.Members)
        {
            this.response = await AuthApi.PostAsync(
                PeteToken, "/register-competitor", new RegisterCompetitor(this.competitionId, member.PersonRef));
            this.response.EnsureSuccessStatusCode();
        }
    }

    [When("^Pete deletes the group$")]
    public async Task WhenPeteDeletesTheGroup()
    {
        this.response = await AuthApi.PostAsync(
            PeteToken, "/delete-pilot-group", new DeletePilotGroup(this.groupId));
        this.response.EnsureSuccessStatusCode();
    }

    // ----------------------------------------------------------------- Then

    [Then("^the picker lists exactly one group with two members$")]
    public async Task ThenThePickerListsExactlyOneGroupWithTwoMembers()
    {
        var groups = await AuthApi.ReadAsync<List<PilotGroupSummary>>(
            await AuthApi.GetAsync(PeteToken, new Uri("/pilot-groups", UriKind.RelativeOrAbsolute)));

        // Scoped to this scenario's slug: xunit does not promise scenario
        // order, so another scenario's group (the "second persona" scenario
        // also acts as Pete and leaves its group behind while it runs) may be
        // in the list. This scenario's group must still be the only one with
        // its name, and no duplicate may have been created.
        var mine = groups.Where(g => g.Name == $"NZ pilots {this.slug}").ToList();
        mine.Should().ContainSingle();
        mine[0].Id.Should().Be(this.groupId);
        mine[0].Members.Should().Equal(this.pilots[0], this.pilots[1]);
    }

    [Then(@"^the pilot-group response is (\d+) refusing with ([\w.]+)$")]
    public async Task ThenThePilotGroupResponseIsRefusingWith(int status, string code)
    {
        this.response!.StatusCode.Should().Be((HttpStatusCode)status);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be(code);
    }

    [Then("^the group reads back with its new name and two members$")]
    public async Task ThenTheGroupReadsBackWithItsNewNameAndTwoMembers()
    {
        var view = await AuthApi.ReadAsync<PilotGroupView>(
            await AuthApi.GetAsync(PeteToken, new Uri($"/pilot-group?id={this.groupId.Value}", UriKind.RelativeOrAbsolute)));

        view.Id.Should().Be(this.groupId);
        view.Name.Should().Be($"Canterbury pilots {this.slug}");
        view.Members.Select(m => m.PersonRef).Should().Equal(this.pilots[0], this.pilots[1]);
        view.Members.Select(m => m.Name).Should().Equal("Pilot Groups 1", "Pilot Groups 2");
    }

    [Then("^the competition field holds exactly those two persons, numbered$")]
    public async Task ThenTheCompetitionFieldHoldsExactlyThoseTwoPersonsNumbered()
    {
        var view = await AuthApi.ReadAsync<CompetitionView>(
            await AuthApi.GetAsync(PeteToken, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute)));

        view.Competition.Competitors.Select(c => c.PersonRef).Should().Equal(this.pilots[0], this.pilots[1]);
        view.Competition.Competitors.Select(c => c.CompetitorNumber).Should().Equal(1, 2);
    }

    [Then("^the competition payload contains no group reference$")]
    public async Task ThenTheCompetitionPayloadContainsNoGroupReference()
    {
        var body = await (await AuthApi.GetAsync(PeteToken, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute)))
            .Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        // The engine-agnostic pin (WI-8): the created competition records
        // only chosen persons, never which group aided the pick. No phase is
        // drawn here, so no draw-group vocabulary is present either — the
        // assertion is that NOTHING pilot-group-shaped leaked in.
        body.Should().NotContainEquivalentOf("pilotgroup");
        body.Should().NotContain(this.groupId.Value.ToString());
    }

    [Then(@"^the group reads back as pilotGroup\.notFound$")]
    public async Task ThenTheGroupReadsBackAsNotFound()
    {
        var getResponse = await AuthApi.GetAsync(PeteToken, new Uri($"/pilot-group?id={this.groupId.Value}", UriKind.RelativeOrAbsolute));

        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthApi.ProblemTitleAsync(getResponse)).Should().Be("pilotGroup.notFound");
    }

    [Then("^the group name is reusable for a new group$")]
    public async Task ThenTheGroupNameIsReusableForANewGroup()
    {
        // Gated on WI-6's both-backend explicit-delete proof (green): the
        // reuse boundary is the arbiter, not the fold.
        var reused = await AuthApi.PostCommandAsync<PilotGroupId>(
            PeteToken, "/create-pilot-group",
            new CreatePilotGroup($"Canterbury pilots {this.slug}", []));
        this.createdGroups.Add(reused);

        reused.Should().NotBe(this.groupId);
    }

    [Then("^Tama's picker lists none of Pete's groups$")]
    public async Task ThenTamasPickerListsNoneOfPetesGroups()
    {
        var groups = await AuthApi.ReadAsync<List<PilotGroupSummary>>(
            await AuthApi.GetAsync(TamaToken, new Uri("/pilot-groups", UriKind.RelativeOrAbsolute)));

        groups.Should().NotContain(g => g.Id == this.groupId);
    }

    [Then("^the group reads back with (\\d+) members?$")]
    public async Task ThenTheGroupReadsWithNMembers(int count)
    {
        var view = await AuthApi.ReadAsync<PilotGroupView>(
            await AuthApi.GetAsync(PeteToken, new Uri($"/pilot-group?id={this.groupId.Value}", UriKind.RelativeOrAbsolute)));

        view.Members.Should().HaveCount(count);
    }

    // ----------------------------------------------------------------- Hooks

    // xunit promises no scenario order, so any scenario's groups can be in the
    // shared auth store while the others run. Deleting what each scenario
    // created keeps the picker assertions independent of that order (the
    // scoped assertion above is the second line of defence). Best effort: a
    // scenario may already have deleted a group in a step, and a failed
    // scenario may never have created one.
    [AfterScenario]
    public async Task DeleteCreatedGroups()
    {
        foreach (var createdGroupId in this.createdGroups.DistinctBy(g => g.Value))
        {
            await AuthApi.PostAsync(PeteToken, "/delete-pilot-group", new DeletePilotGroup(createdGroupId));
        }
    }
}

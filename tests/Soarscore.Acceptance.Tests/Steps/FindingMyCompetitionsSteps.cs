// Each scenario signs in fresh identities, so the shared store's other competitions never
// appear in their lists. The refused-read Then step is shared with the entries read.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class FindingMyCompetitionsSteps(RefusedReadState refusal)
{
    private const string Path = "/my-competitions";

    private static string PeteToken => TestJwt.ForPerson(AuthActors.Organiser);

    private readonly Dictionary<string, (string Token, PersonId PersonId)> pilots = [];

    private readonly Dictionary<string, CompetitionId> competitions = [];

    private readonly List<PersonId> grantedOrganisers = [];

    private List<MyCompetition> listed = [];

    // ---------------------------------------------------------------- Given

    [Given("^(Aroha|Ben) has signed in as a pilot$")]
    public async Task GivenAPilotHasSignedIn(string name)
    {
        var slug = $"mine-{Guid.NewGuid():N}";
        var token = TestJwt.ForIdentity($"mock|{slug}", $"{slug}@example.com", name);
        var view = await AuthApi.PostCommandAsync<LinkSignInView>(token, "/link-sign-in", new LinkSignIn());
        this.pilots[name] = (token, view.PersonId);
    }

    [Given(@"^(Aroha|Ben) is entered in the ""(.*)"" competition dated (\d{4}-\d{2}-\d{2})$")]
    public async Task GivenAPilotIsEnteredInACompetition(string name, string competition, string date)
    {
        var id = await CreateCompetitionAsync(competition, DateOnly.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        await AuthApi.PostCommandAsync<CompetitorId>(
            PeteToken, "/register-competitor", new RegisterCompetitor(id, this.pilots[name].PersonId));
    }

    [Given(@"^Aroha organises the ""(.*)"" competition without flying in it$")]
    public async Task GivenArohaOrganisesACompetitionWithoutFlying(string competition) =>
        await CreateCompetitionAsync(competition, new DateOnly(2030, 10, 12), this.pilots["Aroha"].Token);

    [Given("^Aroha is also an organiser$")]
    public async Task GivenArohaIsAlsoAnOrganiser()
    {
        var personId = this.pilots["Aroha"].PersonId;
        (await AuthApi.PostAsync(PeteToken, "/grant-role", new GrantRole(personId, PersonRole.Organiser)))
            .EnsureSuccessStatusCode();
        this.grantedOrganisers.Add(personId);
    }

    [Given(@"^Aroha is withdrawn from ""(.*)""$")]
    public async Task GivenArohaIsWithdrawnFrom(string competition)
    {
        var competitor = await CompetitorOfAsync(this.competitions[competition], this.pilots["Aroha"].PersonId);
        (await AuthApi.PostAsync(
                PeteToken, "/withdraw-competitor", new WithdrawCompetitor(this.competitions[competition], competitor)))
            .EnsureSuccessStatusCode();
    }

    // ----------------------------------------------------------------- When

    [When("^Aroha asks for her competitions$")]
    public async Task WhenArohaAsksForHerCompetitions() => await ListAsync(this.pilots["Aroha"].Token);

    [When("^someone with no linked person asks for their competitions$")]
    public async Task WhenSomeoneWithNoLinkedPersonAsks()
    {
        var slug = $"unlinked-{Guid.NewGuid():N}";
        await ListAsync(TestJwt.ForIdentity($"mock|{slug}", $"{slug}@example.com", "Stranger"));
    }

    [When("^an anonymous caller asks for their competitions$")]
    public async Task WhenAnAnonymousCallerAsks() => refusal.Response = await AuthApi.GetAnonymousAsync(Path);

    // ----------------------------------------------------------------- Then

    [Then(@"^her list holds exactly ""([^""]*)""$")]
    public void ThenHerListHoldsExactlyOne(string competition) => AssertListed(competition);

    [Then(@"^her list holds exactly ""([^""]*)"" and ""([^""]*)""$")]
    public void ThenHerListHoldsExactlyTwo(string first, string second) => AssertListed(first, second);

    [Then("^her list is empty$")]
    public void ThenHerListIsEmpty() => this.listed.Should().BeEmpty();

    [Then("^each row names the competitor the competition shows for her$")]
    public async Task ThenEachRowNamesHerCompetitor()
    {
        foreach (var row in this.listed)
        {
            row.CompetitorRef.Should().Be(await CompetitorOfAsync(row.CompetitionRef, this.pilots["Aroha"].PersonId));
        }
    }

    [Then("^no row is flagged withdrawn$")]
    public void ThenNoRowIsFlaggedWithdrawn() => this.listed.Should().OnlyContain(row => !row.Withdrawn);

    [Then(@"^only ""(.*)"" is flagged withdrawn$")]
    public void ThenOnlyIsFlaggedWithdrawn(string competition) =>
        this.listed.Where(row => row.Withdrawn).Select(row => row.CompetitionRef)
            .Should().Equal(this.competitions[competition]);

    // The auth store is shared, so a granted role does not outlive its scenario.
    [AfterScenario]
    public async Task RevokeGrantedOrganisers()
    {
        foreach (var personId in this.grantedOrganisers)
        {
            await AuthApi.PostAsync(PeteToken, "/revoke-role", new RevokeRole(personId, PersonRole.Organiser));
        }
    }

    private void AssertListed(params string[] names) =>
        this.listed.Select(row => row.CompetitionRef)
            .Should().Equal(names.Select(name => this.competitions[name]).OrderBy(id => id.Value));

    private async Task ListAsync(string token)
    {
        var response = await AuthApi.GetAsync(token, new Uri(Path, UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        this.listed = await AuthApi.ReadAsync<List<MyCompetition>>(response);
    }

    private async Task<CompetitionId> CreateCompetitionAsync(string name, DateOnly date, string? organiser = null)
    {
        var token = organiser ?? PeteToken;
        var contentHash = await AuthApi.PostCommandAsync<string>(
            token, "/publish-class-definition",
            new PublishClassDefinition(Corpus.All.Single(c => c.FileName == "30-f5j").Definition));
        var id = await AuthApi.PostCommandAsync<CompetitionId>(
            token, "/create-competition",
            new CreateCompetition($"{name} {Guid.NewGuid():N}", "Taupo", date, date, contentHash));
        this.competitions[name] = id;
        return id;
    }

    private static async Task<CompetitorId> CompetitorOfAsync(CompetitionId competitionId, PersonId personId)
    {
        var view = await AuthApi.ReadAsync<CompetitionView>(
            await AuthApi.GetAsync(PeteToken, new Uri($"/competition?id={competitionId.Value}", UriKind.Relative)));
        return view.Competition.Competitors.Single(c => c.PersonRef == personId).Id;
    }

    private sealed record LinkSignInView(PersonId PersonId);
}

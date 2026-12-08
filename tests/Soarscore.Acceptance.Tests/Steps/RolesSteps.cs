// authentication-and-authorisation.md WI-10 — Roles.feature's steps. Every
// acting principal is a persona token; every target is a PersonId resolved by
// a sign-in (D2: roles and personhood come from the read model, and this
// feature proves a revoke bites on the next call, with the same token).
// The roster check is the security review of 2026-09-16's D4 deviation —
// /people is organiser-only.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class RolesSteps(CapturePolicyState capturePolicyState)
{
    private readonly CapturePolicyState capturePolicyState = capturePolicyState;
    private readonly Dictionary<AuthPersona, PersonId> personIds = [];
    private HttpResponseMessage? response;
    private CompetitionId competitionId;

    private Uri EventLogUri() =>
        new($"/competition-event-log?id={this.competitionId.Value}", UriKind.Relative);

    private async Task<PersonId> PersonIdOfAsync(AuthPersona persona)
    {
        if (this.personIds.TryGetValue(persona, out var known))
        {
            return known;
        }

        var signInResponse = await AuthApi.PostAsync(TestJwt.ForPerson(persona), "/link-sign-in", new LinkSignIn());
        signInResponse.EnsureSuccessStatusCode();
        var personId = (await AuthApi.ReadAsync<LinkSignInView>(signInResponse)).PersonId;
        this.personIds[persona] = personId;
        return personId;
    }

    // ---------------------------------------------------------------- Given

    [Given("^(Tama|FieldRig|Nova) has signed in$")]
    public async Task GivenPersonaHasSignedIn(string persona) =>
        await PersonIdOfAsync(persona switch
        {
            "Tama" => AuthActors.Competitor,
            "FieldRig" => AuthActors.Unlinked,
            _ => AuthActors.Bootstrap,
        });

    [Given("^a competition exists$")]
    public async Task GivenACompetitionExists()
    {
        var organiser = TestJwt.ForPerson(AuthActors.Organiser);
        var contentHash = await AuthApi.PostCommandAsync<string>(
            organiser, "/publish-class-definition",
            new PublishClassDefinition(Corpus.All.Single(c => c.FileName == "30-f5j").Definition));
        this.competitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            organiser, "/create-competition",
            new CreateCompetition($"EventLogAccess {Guid.NewGuid():N}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));
    }

    // ----------------------------------------------------------------- When

    [When("^(Pete|Tama) reads the competition's event log$")]
    public async Task WhenPersonaReadsTheCompetitionsEventLog(string persona) =>
        this.response = await AuthApi.GetAsync(
            TestJwt.ForPerson(persona == "Pete" ? AuthActors.Organiser : AuthActors.Competitor), EventLogUri());

    [When("^an anonymous caller reads the competition's event log$")]
    public async Task WhenAnAnonymousCallerReadsTheCompetitionsEventLog() =>
        this.response = await AuthApi.GetAnonymousAsync(EventLogUri().ToString());

    [When("^Pete grants (Tama|FieldRig) the Competitor role$")]
    public async Task WhenPeteGrantsTheCompetitorRole(string persona)
    {
        var personId = await PersonIdOfAsync(persona == "Tama" ? AuthActors.Competitor : AuthActors.Unlinked);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/grant-role", new GrantRole(personId, PersonRole.Competitor));
        this.response.EnsureSuccessStatusCode();
    }

    [When("^Pete revokes (Tama|FieldRig|Nova)'s Competitor role$")]
    public async Task WhenPeteRevokesTheCompetitorRole(string persona)
    {
        var personId = await PersonIdOfAsync(persona switch
        {
            "Tama" => AuthActors.Competitor,
            "FieldRig" => AuthActors.Unlinked,
            _ => AuthActors.Bootstrap,
        });
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/revoke-role", new RevokeRole(personId, PersonRole.Competitor));
        this.response.EnsureSuccessStatusCode();
    }

    [When("^Pete revokes Nova's Organiser role$")]
    public async Task WhenPeteRevokesNovasOrganiserRole()
    {
        var personId = await PersonIdOfAsync(AuthActors.Bootstrap);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/revoke-role", new RevokeRole(personId, PersonRole.Organiser));
        this.response.EnsureSuccessStatusCode();
    }

    [When("^Pete attempts to revoke his own Organiser role$")]
    public async Task WhenPeteAttemptsToRevokeHisOwnOrganiserRole()
    {
        var personId = await PersonIdOfAsync(AuthActors.Organiser);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/revoke-role", new RevokeRole(personId, PersonRole.Organiser));
    }

    [When("^Tama attempts to grant FieldRig the Competitor role$")]
    public async Task WhenTamaAttemptsToGrantTheCompetitorRole()
    {
        var personId = await PersonIdOfAsync(AuthActors.Unlinked);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/grant-role", new GrantRole(personId, PersonRole.Competitor));
    }

    [When("^Tama reads /people$")]
    public async Task WhenTamaReadsPeople() =>
        this.response = await AuthApi.GetAsync(TestJwt.ForPerson(AuthActors.Competitor), new Uri("/people", UriKind.RelativeOrAbsolute));

    // ss_auth_test_coverage_gaps WI-2 — the negative arms for the remaining
    // organiser-only rows. Each sends the real command shape with Tama's
    // competitor token: the pipeline denies before any handler runs, so the
    // request bodies only need to be well-formed enough to bind.

    [When("^Tama attempts to bind an identity to FieldRig$")]
    public async Task WhenTamaAttemptsToBindAnIdentityToFieldRig()
    {
        var personId = await PersonIdOfAsync(AuthActors.Unlinked);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/bind-identity",
            new BindIdentity(personId, "auth0", $"tama-case-gap-{Guid.NewGuid():N}"));
    }

    [When("^Tama attempts to revoke FieldRig's Competitor role$")]
    public async Task WhenTamaAttemptsToRevokeFieldRigsCompetitorRole()
    {
        var personId = await PersonIdOfAsync(AuthActors.Unlinked);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/revoke-role",
            new RevokeRole(personId, PersonRole.Competitor));
    }

    [When("^Tama attempts to configure capture policy$")]
    public async Task WhenTamaAttemptsToConfigureCapturePolicy()
    {
        // The F5J Background (CapturePolicySteps' Given) seeds the state the
        // organiser-only ConfigureCapturePolicy row guards; the refusal is the
        // pipeline's, before the handler sees the body.
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/configure-capture-policy",
            new ConfigureCapturePolicy(
                this.capturePolicyState.CompetitionId, new CapturePolicy(CapturePolicyMode.OrganisersOnly, [])));
    }

    [When("^Tama attempts to create a competition$")]
    public async Task WhenTamaAttemptsToCreateACompetition()
    {
        const string contentHash = "0000000000000000000000000000000000000000000000000000000000000000";
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/create-competition",
            new CreateCompetition(
                $"Case Gap {Guid.NewGuid():N}", "Taupo",
                new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));
    }

    [When("^FieldRig renames herself$")]
    public async Task WhenFieldRigRenamesHerself() => await RenameRigAsync();

    [When("^FieldRig renames herself again$")]
    public async Task WhenFieldRigRenamesHerselfAgain() => await RenameRigAsync();

    private async Task RenameRigAsync()
    {
        var personId = await PersonIdOfAsync(AuthActors.Unlinked);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Unlinked), "/rename-person", new RenamePerson(personId, $"Field Rig {Guid.NewGuid():N}"));
    }

    [When("^FieldRig renames Tama$")]
    public async Task WhenFieldRigRenamesTama()
    {
        var personId = await PersonIdOfAsync(AuthActors.Competitor);
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Unlinked), "/rename-person", new RenamePerson(personId, "Not Tama"));
    }

    // ----------------------------------------------------------------- Then

    [Then("^the rename is accepted$")]
    public void ThenTheRenameIsAccepted() => this.response!.IsSuccessStatusCode.Should().BeTrue();

    [Then(@"^the response is 403 refusing with auth\.forbidden$")]
    public async Task ThenTheResponseIs403RefusingWithForbidden()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.forbidden");
    }

    [Then(@"^the response is 409 refusing with person\.lastOrganiser$")]
    public async Task ThenTheResponseIs409RefusingWithLastOrganiser()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("person.lastOrganiser");
    }

    [Then("^the event log is returned$")]
    public void ThenTheEventLogIsReturned() => this.response!.StatusCode.Should().Be(HttpStatusCode.OK);

    [Then("^the event log read is refused as not signed in$")]
    public async Task ThenTheEventLogReadIsRefusedAsNotSignedIn()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.notAuthenticated");
    }

    [Then("^/who-am-i shows (Tama|FieldRig) holding (the Competitor role|no roles)$")]
    public static async Task ThenWhoAmIShowsThePersonaHolding(string persona, string holding)
    {
        var actor = persona == "Tama" ? AuthActors.Competitor : AuthActors.Unlinked;
        var view = await AuthApi.ReadAsync<WhoAmIView>(
            await AuthApi.GetAsync(TestJwt.ForPerson(actor), new Uri("/who-am-i", UriKind.RelativeOrAbsolute)));

        if (holding == "the Competitor role")
        {
            view.Roles.Should().Contain(PersonRole.Competitor);
        }
        else
        {
            view.Roles.Should().BeEmpty();
        }
    }

    private sealed record LinkSignInView(PersonId PersonId);

    private sealed record WhoAmIView(bool IsAuthenticated, PersonId? PersonId, IReadOnlyList<PersonRole> Roles, string? Name);
}

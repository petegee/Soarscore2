// The sign-in command has no body, so every When differs only in token. Creation scenarios
// mint fresh identities (order is by method name); bootstrap Nova is shared, re-granted.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.People;
using Soarscore.Domain.People;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class SigningInSteps
{
    // Per-scenario identity: fresh every scenario, so "a first sign-in
    // creates the person" is true no matter which order the facts run in.
    private readonly string newcomerSub = $"mock|aroha-{Guid.NewGuid():N}";
    private readonly string secondProviderSub;
    private readonly string newcomerEmail;

    private PersonId newcomerPersonId;
    private PersonId preRegisteredPersonId;
    private string preRegisteredName = "Pre Registered";
    private HttpResponseMessage? response;

    // Fresh identities each scenario, so neither the race nor the casing case collides.
    private readonly string concurrentSub = $"mock|concurrent-{Guid.NewGuid():N}";
    private readonly string concurrentEmail = $"concurrent-{Guid.NewGuid():N}@example.org";
    private readonly string caseSubject = $"case-rig-{Guid.NewGuid():N}";
    private HttpResponseMessage[]? concurrentResponses;
    private HttpResponseMessage? secondBindResponse;

    public SigningInSteps()
    {
        var id = Guid.NewGuid().ToString("N");
        this.secondProviderSub = $"google-oauth2|aroha-{id}-alt";
        this.newcomerEmail = $"aroha-{id}@example.org";
    }

    private static async Task<HttpResponseMessage> SignInAsync(string token) =>
        await AuthApi.PostAsync(token, "/link-sign-in", new LinkSignIn());

    // ----------------------------------------------------------------- When

    [When("^an anonymous caller posts to /link-sign-in$")]
    public async Task WhenAnAnonymousCallerPostsToLinkSignIn()
    {
        this.response = await AuthApi.PostAnonymousAsync("/link-sign-in", new LinkSignIn());
    }

    [When("^(Aroha|Nova) signs in$")]
    public async Task WhenThePersonaSignsIn(string persona)
    {
        this.response = await SignInAsync(persona == "Aroha"
            ? TestJwt.ForIdentity(this.newcomerSub, this.newcomerEmail, "Aroha")
            : TestJwt.ForPerson(AuthActors.Bootstrap));
        this.response.EnsureSuccessStatusCode();

        if (persona == "Aroha")
        {
            this.newcomerPersonId = (await AuthApi.ReadAsync<LinkSignInView>(this.response)).PersonId;
        }
    }

    [Given("^Aroha has signed in$")]
    public async Task GivenArohaHasSignedIn() => await WhenThePersonaSignsIn("Aroha");

    [Given("^an organiser has pre-registered a person under Aroha's email$")]
    public async Task GivenAnOrganiserHasPreRegisteredAPersonUnderArohasEmail()
    {
        // Organiser pre-registration with no identity links is what the email match links on
        // first sign-in. /register-person returns the bare PersonId.
        var registered = await AuthApi.PostCommandAsync<PersonIdView>(
            TestJwt.ForPerson(AuthActors.Organiser),
            "/register-person",
            new RegisterPerson("Pre Registered", new ContactDetails { Email = this.newcomerEmail }, null));
        this.preRegisteredPersonId = new PersonId(registered.Value);
    }

    [Given("^an organiser has pre-registered a person under Aroha's email in capital letters$")]
    public async Task GivenAnOrganiserHasPreRegisteredAPersonUnderArohasEmailInCapitalLetters()
    {
        this.preRegisteredName = $"Pre Registered {Guid.NewGuid():N}";
        var registered = await AuthApi.PostCommandAsync<PersonIdView>(
            TestJwt.ForPerson(AuthActors.Organiser),
            "/register-person",
            new RegisterPerson(this.preRegisteredName, new ContactDetails { Email = this.newcomerEmail.ToUpperInvariant() }, null));
        this.preRegisteredPersonId = new PersonId(registered.Value);
    }

    [When("^an organiser registers another person under Aroha's email in capital letters$")]
    public async Task WhenAnOrganiserRegistersAnotherPersonUnderArohasEmailInCapitalLetters()
    {
        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser),
            "/register-person",
            new RegisterPerson(
                $"Duplicate {Guid.NewGuid():N}",
                new ContactDetails { Email = this.newcomerEmail.ToUpperInvariant() },
                null));
    }

    [When("^Aroha signs in again$")]
    public async Task WhenArohaSignsInAgain() => await WhenThePersonaSignsIn("Aroha");

    [When("^the same email signs in through google-oauth2$")]
    public async Task WhenTheSameEmailSignsInThroughASecondProvider()
    {
        // The matched person already holds a sign-in, so the 409 is asserted by the Then.
        this.response = await SignInAsync(TestJwt.ForIdentity(this.secondProviderSub, this.newcomerEmail, "Aroha"));
    }

    [When("^a caller whose token email is not verified signs in$")]
    public async Task WhenAnUnverifiedEmailCallerSignsIn()
    {
        // email_verified = false with no person under the email: creation is refused.
        this.response = await SignInAsync(
            TestJwt.ForIdentityWithoutVerifiedEmail(this.newcomerSub, this.newcomerEmail, "Aroha"));
    }

    [When("^Aroha sets their contact email to the bootstrap organiser's address$")]
    public async Task WhenArohaSetsTheirContactEmailToTheBootstrapOrganisersAddress()
    {
        // The contact email is the email-match and bootstrap key, so claiming Nova's address
        // must be refused.
        this.response = await AuthApi.PostAsync(
            TestJwt.ForIdentity(this.newcomerSub, this.newcomerEmail, "Aroha"),
            "/change-person-contact-details",
            new ChangePersonContactDetails(this.newcomerPersonId, new ContactDetails { Email = AuthActors.Bootstrap.Email }));
    }

    // Two simultaneous first sign-ins: the (Provider, Subject) unique index decides and the
    // handler's bounded retry resolves the loser.

    [When("^two callers sign in at the same time through the same new identity$")]
    public async Task WhenTwoCallersSignInConcurrentlyThroughTheSameNewIdentity()
    {
        var token = TestJwt.ForIdentity(this.concurrentSub, this.concurrentEmail, "Rig");
        var first = SignInAsync(token);
        var second = SignInAsync(token);
        this.concurrentResponses = await Task.WhenAll(first, second);
    }

    [Then("^both sign-ins succeed and return the same person$")]
    public async Task ThenBothSignInsSucceedAndReturnTheSamePerson()
    {
        this.concurrentResponses!.Should().HaveCount(2);
        foreach (var sign in this.concurrentResponses)
        {
            sign.EnsureSuccessStatusCode();
        }

        var personIds = new List<PersonId>();
        foreach (var sign in this.concurrentResponses)
        {
            personIds.Add((await AuthApi.ReadAsync<LinkSignInView>(sign)).PersonId);
        }

        personIds.Distinct().Should().ContainSingle(
            "the unique index arbitrates the race and the bounded retry resolves the loser — one person, no duplicate");
    }

    // A case-variant second bind for one subject is refused by the unique index (409), never
    // stored as an unresolvable second identity row.

    [When(@"^Pete binds the identity provider (\S+) to a new person$")]
    public async Task WhenPeteBindsTheIdentityProviderToANewPerson(string provider)
    {
        var personId = await AuthApi.PostCommandAsync<PersonIdView>(
            TestJwt.ForPerson(AuthActors.Organiser), "/register-person",
            new RegisterPerson(
                $"Case Rig {Guid.NewGuid():N}",
                new ContactDetails { Email = $"case-rig-{Guid.NewGuid():N}@example.org".ToLowerInvariant() },
                null));

        this.response = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/bind-identity",
            new BindIdentity(new PersonId(personId.Value), provider, this.caseSubject));
        this.response.EnsureSuccessStatusCode();
    }

    [When(@"^Pete binds the identity provider (\S+) with the same subject to another new person$")]
    public async Task WhenPeteBindsTheCaseVariantToAnotherNewPerson(string provider)
    {
        var personId = await AuthApi.PostCommandAsync<PersonIdView>(
            TestJwt.ForPerson(AuthActors.Organiser), "/register-person",
            new RegisterPerson(
                $"Case Rig Alt {Guid.NewGuid():N}",
                new ContactDetails { Email = $"case-rig-alt-{Guid.NewGuid():N}@example.org".ToLowerInvariant() },
                null));

        // Refused post-fix (the variant normalises onto the first bind's index
        // key); pre-fix both binds pass — so no EnsureSuccessStatusCode here.
        this.secondBindResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Organiser), "/bind-identity",
            new BindIdentity(new PersonId(personId.Value), provider, this.caseSubject));
    }

    [Then("^the second bind is refused as a unique identity conflict$")]
    public async Task ThenTheSecondBindIsRefusedAsAUniqueIdentityConflict()
    {
        this.secondBindResponse!.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemTitleAsync(this.secondBindResponse)).Should().Be("eventStore.uniqueConstraintViolation");
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^the response is 401 refusing with auth\.notAuthenticated$")]
    public async Task ThenTheResponseIs401RefusingWithNotAuthenticated()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.notAuthenticated");
    }

    [Then(@"^the response is 403 refusing with auth\.signIn\.emailNotVerified$")]
    public async Task ThenTheResponseIs403RefusingWithEmailNotVerified()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.signIn.emailNotVerified");
    }

    [Then(@"^the response is 403 refusing with auth\.contact\.emailOwnership$")]
    public async Task ThenTheResponseIs403RefusingWithEmailOwnership()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.contact.emailOwnership");
    }

    [Then(@"^the response is 409 refusing with auth\.signIn\.explicitLinkRequired$")]
    public async Task ThenTheResponseIs409RefusingWithExplicitLinkRequired()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.signIn.explicitLinkRequired");
    }

    // The response does not distinguish created from linked (no account-existence oracle).
    [Then("^the sign-in returns the person$")]
    public async Task ThenTheSignInReturnsThePerson()
    {
        var result = await AuthApi.ReadAsync<LinkSignInView>(this.response!);
        result.PersonId.Should().NotBeNull();
        this.newcomerPersonId = result.PersonId;
    }

    [Then("^returns the same person$")]
    public void ThenTheSignInReturnsTheSamePerson()
    {
        var result = AuthApi.ReadAsync<LinkSignInView>(this.response!).GetAwaiter().GetResult();
        result.PersonId.Should().Be(this.newcomerPersonId);
    }

    [Then("^the sign-in returns the pre-registered person$")]
    public void ThenTheSignInReturnsThePreRegisteredPerson()
    {
        var result = AuthApi.ReadAsync<LinkSignInView>(this.response!).GetAwaiter().GetResult();
        result.PersonId.Should().Be(this.preRegisteredPersonId);
    }

    [Then("^the registration is refused as a duplicate$")]
    public async Task ThenTheRegistrationIsRefusedAsADuplicate()
    {
        this.response!.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("eventStore.uniqueConstraintViolation");
    }

    [Then("^searching people by that name finds exactly one person, holding Aroha's email in lowercase$")]
    public async Task ThenSearchingPeopleByThatNameFindsExactlyOnePersonHoldingArohasEmailInLowercase()
    {
        var found = await AuthApi.ReadAsync<List<PersonRow>>(
            await AuthApi.GetAsync(
                TestJwt.ForPerson(AuthActors.Organiser),
                new Uri($"/people?name={Uri.EscapeDataString(this.preRegisteredName)}", UriKind.Relative)));

        found.Should().ContainSingle().Which.Email.Should().Be(this.newcomerEmail.ToLowerInvariant());
    }

    [Then("^/who-am-i resolves the refused identity to no person$")]
    public async Task ThenWhoAmIResolvesTheRefusedIdentityToNoPerson()
    {
        // The 409 linked nothing: the refused identity still resolves to an
        // authenticated-but-unlinked caller — nobody's person, no roles.
        var view = await AuthApi.ReadAsync<WhoAmIView>(
            await AuthApi.GetAsync(TestJwt.ForIdentity(this.secondProviderSub, this.newcomerEmail, "Aroha"), new Uri("/who-am-i", UriKind.RelativeOrAbsolute)));

        view.IsAuthenticated.Should().BeTrue();
        view.PersonId.Should().BeNull();
        view.Roles.Should().BeEmpty();
    }

    [Then("^/who-am-i resolves the newcomer to that person holding no roles$")]
    public async Task ThenWhoAmIResolvesTheNewcomerToThatPersonHoldingNoRoles()
    {
        var view = await AuthApi.ReadAsync<WhoAmIView>(
            await AuthApi.GetAsync(TestJwt.ForIdentity(this.newcomerSub, this.newcomerEmail, "Aroha"), new Uri("/who-am-i", UriKind.RelativeOrAbsolute)));

        view.IsAuthenticated.Should().BeTrue();
        view.PersonId.Should().Be(this.newcomerPersonId);
        view.Roles.Should().BeEmpty();
    }

    [Then("^/who-am-i shows Nova holding the Organiser role$")]
    public static async Task ThenWhoAmIShowsNovaHoldingTheOrganiserRole()
    {
        var view = await AuthApi.ReadAsync<WhoAmIView>(
            await AuthApi.GetAsync(TestJwt.ForPerson(AuthActors.Bootstrap), new Uri("/who-am-i", UriKind.RelativeOrAbsolute)));

        view.IsAuthenticated.Should().BeTrue();
        view.PersonId.Should().NotBeNull();
        view.Roles.Should().Contain(PersonRole.Organiser);
    }

    // The wire shapes — read with the server's own serialiser options.
    private sealed record LinkSignInView(PersonId PersonId);

    private sealed record WhoAmIView(bool IsAuthenticated, PersonId? PersonId, IReadOnlyList<PersonRole> Roles, string? Name);

    private sealed record PersonRow(PersonId Id, string Name, string Email);

    private sealed record PersonIdView(Guid Value);
}

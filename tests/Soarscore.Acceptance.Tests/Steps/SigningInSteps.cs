// authentication-and-authorisation.md WI-10 — SigningIn.feature's steps, all
// through the mock-mode factory over real HTTP. The sign-in command carries
// no body fields at all (WI-7: identity comes from the validated token, never
// request JSON), so every When is the same POST differing only in token.
//
// The creation scenarios mint a per-scenario identity (never seeded, never
// seen by an earlier scenario): xunit.v3 orders facts by method name, not
// declaration order, so a fixed "newcomer" persona could already exist by the
// time "a first sign-in creates the person" runs. Nova — the bootstrap-listed
// persona — is the one shared identity here, and her scenario is
// order-independent by construction: her sign-in re-grants the Organiser role
// idempotently (D3), however many times a run revokes it elsewhere.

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

    // ss_auth_test_coverage_gaps WI-6/WI-8 — the store-backed concurrency and
    // provider-casing scenarios. Per-scenario identities again: fresh every
    // scenario, so neither the race nor the case-variant subject collides
    // with an identity any earlier scenario bound.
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
        // D5 arm 2's legitimate half: organiser pre-registration (RegisterPerson
        // is organiser-only), the person holding no identity links — the shape
        // the email-match arm still links on first sign-in.
        // /register-person returns the bare PersonId — {"value": "<guid>"} on
        // the wire (LinkSignInResult's nested shape is why its own view reads
        // PersonId directly).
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
        // Refused under secure-automatic-identity-linking.md: the person the
        // email matches already holds Aroha's first sign-in — the Then asserts
        // the 409, so no EnsureSuccessStatusCode here.
        this.response = await SignInAsync(TestJwt.ForIdentity(this.secondProviderSub, this.newcomerEmail, "Aroha"));
    }

    [When("^a caller whose token email is not verified signs in$")]
    public async Task WhenAnUnverifiedEmailCallerSignsIn()
    {
        // The per-scenario newcomer identity, minted with email_verified =
        // false: no person exists under its email, so this is the create arm
        // the verification gate refuses (security review 2026-09-16).
        this.response = await SignInAsync(
            TestJwt.ForIdentityWithoutVerifiedEmail(this.newcomerSub, this.newcomerEmail, "Aroha"));
    }

    [When("^Aroha sets their contact email to the bootstrap organiser's address$")]
    public async Task WhenArohaSetsTheirContactEmailToTheBootstrapOrganisersAddress()
    {
        // The attack shape (secure-automatic-identity-linking.md): the
        // contact email is D5's email-match key and D3's bootstrap key, so a
        // self-edit claiming Nova's address is exactly what must refuse.
        this.response = await AuthApi.PostAsync(
            TestJwt.ForIdentity(this.newcomerSub, this.newcomerEmail, "Aroha"),
            "/change-person-contact-details",
            new ChangePersonContactDetails(this.newcomerPersonId, new ContactDetails { Email = AuthActors.Bootstrap.Email }));
    }

    // ss_auth_test_coverage_gaps WI-8 — the D5 arbiter end to end over real
    // HTTP and the real store: two simultaneous first sign-ins for one
    // identity, the (Provider, Subject) unique index deciding, the handler's
    // bounded retry resolving the loser idempotently.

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

    // ss_auth_test_coverage_gaps WI-6 (I4) — the bind side of the casing
    // rule. The first bind stores whatever casing arrives; the case-variant
    // second bind for the same subject must be refused by the unique index
    // (409 eventStore.uniqueConstraintViolation) — never a second identity
    // row the sign-in path can never resolve.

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

    // The response carries no created/linked distinction — an account-existence
    // oracle removed by the security review 2026-09-16; the who-am-i and
    // "returns the same person" steps carry the identity resolution coverage.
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

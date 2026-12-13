// Shared steps for the capture-policy and integrations features: real HTTP against the mock-mode factory, per-scenario
// competitions. Phrasings differ from CapturingAScoreSteps' (none-mode factory) to avoid ambiguous bindings.

using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class CapturePolicySteps(CapturePolicyState state)
{
    private readonly CapturePolicyState state = state;

    private static string Pete => TestJwt.ForPerson(AuthActors.Organiser);

    private async Task<PersonId> PersonIdOfAsync(AuthPersona persona)
    {
        if (this.state.PersonIds.TryGetValue(persona.Slug, out var known))
        {
            return known;
        }

        var response = await AuthApi.PostAsync(TestJwt.ForPerson(persona), "/link-sign-in", new LinkSignIn());
        response.EnsureSuccessStatusCode();
        var personId = (await AuthApi.ReadAsync<LinkSignInView>(response)).PersonId;
        this.state.PersonIds[persona.Slug] = personId;
        return personId;
    }

    // ---------------------------------------------------------------- Given

    [Given("^Pete has signed in$")]
    public static void GivenPeteHasSignedIn()
    {
        // Nothing to record: the organiser's authority rides the token, and Pete's PersonId is only ever a target.
    }

    [Given(@"^an F5J competition Pete created with (\d+) registered competitors$")]
    public async Task GivenAnF5JCompetitionPeteCreatedWithRegisteredCompetitors(int count) =>
        await CreateCompetitionAsync(Corpus.All.Single(c => c.FileName == "30-f5j").Definition, count);

    [Given(@"^an F3K task-A competition Pete created with (\d+) registered competitors$")]
    public async Task GivenAnF3KTaskACompetitionPeteCreatedWithRegisteredCompetitors(int count) =>
        await CreateCompetitionAsync(Corpus.All.Single(c => c.FileName == "10-f3k").Definition, count);

    private async Task CreateCompetitionAsync(ClassDefinition definition, int count)
    {
        var contentHash = await AuthApi.PostCommandAsync<string>(
            Pete, "/publish-class-definition",
            new PublishClassDefinition(definition));

        var slug = Guid.NewGuid().ToString("N");
        this.state.CompetitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            Pete, "/create-competition",
            new CreateCompetition($"Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        var competitors = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, count))
        {
            // Competitor 1 is Tama, whose token these features capture with, so competitor-mode scenarios can exercise
            // standing, withdrawal and own-entry binding against the Background's entry.
            var personId = i == 0
                ? await PersonIdOfAsync(AuthActors.Competitor)
                : await AuthApi.PostCommandAsync<PersonId>(
                    Pete, "/register-person",
                    new RegisterPerson($"Pilot {slug}-{i}", new ContactDetails { Email = $"pilot-{slug}-{i}@example.com".ToLowerInvariant() }, null));
            competitors.Add(await AuthApi.PostCommandAsync<CompetitorId>(
                Pete, "/register-competitor", new RegisterCompetitor(this.state.CompetitionId, personId)));
        }

        this.state.Competitors = competitors;
    }

    [Given(@"^the organiser drew a preliminary phase of (\d+) rounds and accepted it$")]
    public async Task GivenTheOrganiserDrewAPreliminaryPhaseAndAcceptedIt(int rounds)
    {
        (await AuthApi.PostAsync(Pete, "/draw-phase", new DrawPhase(this.state.CompetitionId, rounds))).EnsureSuccessStatusCode();
        (await AuthApi.PostAsync(Pete, "/accept-draw", new AcceptDraw(this.state.CompetitionId))).EnsureSuccessStatusCode();
    }

    [Given("^the organiser drew a single task-A round and accepted it$")]
    public async Task GivenTheOrganiserDrewASingleTaskARoundAndAcceptedIt()
    {
        // F3K's preliminary lets the CD name each round's task; Task A allows unlimited attempts, so entries can hold
        // the two flights the late-capture scenario needs (F5J's single attempt, 5.5.11.5 b, cannot).
        (await AuthApi.PostAsync(Pete, "/draw-phase", new DrawPhase(this.state.CompetitionId, 1, ["A"]))).EnsureSuccessStatusCode();
        (await AuthApi.PostAsync(Pete, "/accept-draw", new AcceptDraw(this.state.CompetitionId))).EnsureSuccessStatusCode();
    }

    [Given(@"^an entry opened for competitor (\d+) in round (\d+), group (\d+) with its first flight open$")]
    public async Task GivenAnEntryOpenedForCompetitorInRoundGroupWithFirstFlightOpen(
        int competitorOrdinal, int roundOrdinal, int groupOrdinal)
    {
        var groupId = await AuthApi.ResolveGroupIdAsync(Pete, this.state.CompetitionId.Value, roundOrdinal, groupOrdinal);
        this.state.EntryId = await AuthApi.PostCommandAsync<EntryId>(Pete, "/open-entry",
            new OpenEntry(this.state.CompetitionId, 0, roundOrdinal, 1, groupId, this.state.Competitors[competitorOrdinal - 1]));
        (await AuthApi.PostAsync(Pete, "/open-flight", new OpenFlight(this.state.EntryId))).EnsureSuccessStatusCode();
    }

    [Given(@"^a reflight entry opened for competitor (\d+) in round (\d+), group (\d+) with its first flight open$")]
    public async Task GivenAReflightEntryOpenedForCompetitorInRoundGroupWithFirstFlightOpen(
        int competitorOrdinal, int roundOrdinal, int groupOrdinal)
    {
        // The cross-entry target, opened by the organiser so it works under any mode. Filler role, not Original: the
        // drawn check is relaxed for reflight-role opens, whatever group the draw placed this competitor in.
        var groupId = await AuthApi.ResolveGroupIdAsync(Pete, this.state.CompetitionId.Value, roundOrdinal, groupOrdinal);
        this.state.OtherEntryId = await AuthApi.PostCommandAsync<EntryId>(Pete, "/open-entry",
            new OpenEntry(this.state.CompetitionId, 0, roundOrdinal, 1, groupId, this.state.Competitors[competitorOrdinal - 1], Role: ReflightRole.Filler));
        (await AuthApi.PostAsync(Pete, "/open-flight", new OpenFlight(this.state.OtherEntryId))).EnsureSuccessStatusCode();
    }

    // ----------------------------------------------------------------- When

    [When("^Pete allow-lists (Tama|the machine person) for capture$")]
    public async Task WhenPeteAllowListsForCapture(string who)
    {
        var personId = who == "Tama"
            ? await PersonIdOfAsync(AuthActors.Competitor)
            : this.state.MachinePersonId ?? throw new InvalidOperationException("the machine person is not bound yet");
        this.state.LastResponse = await AuthApi.PostAsync(Pete, "/configure-capture-policy",
            new ConfigureCapturePolicy(this.state.CompetitionId, new CapturePolicy(CapturePolicyMode.AllowList, [personId])));
        this.state.LastResponse.EnsureSuccessStatusCode();
    }

    [When(@"^(Tama|Pete|FieldRig) captures flightTime of (\d+) seconds on the entry$")]
    public async Task WhenThePersonaCapturesFlightTimeOnTheEntry(string who, int seconds)
    {
        var token = who switch
        {
            "Tama" => TestJwt.ForPerson(AuthActors.Competitor),
            "FieldRig" => TestJwt.ForPerson(AuthActors.Unlinked),
            _ => Pete,
        };
        this.state.LastResponse = await AuthApi.PostAsync(token, "/capture-measurement",
            new CaptureMeasurement(this.state.EntryId, 1, "flightTime", MeasuredValue.Of(seconds)));
    }

    [When(@"^Tama opens flight (\d+) on the entry$")]
    public async Task WhenTamaOpensFlightOnTheEntry(int sequence)
    {
        this.state.LastResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/open-flight", new OpenFlight(this.state.EntryId, sequence));
        this.state.LastResponse.EnsureSuccessStatusCode();
    }

    [When(@"^Tama captures flightTime of (\d+) seconds on flight (\d+) of the entry$")]
    public async Task WhenTamaCapturesFlightTimeOnFlightOfTheEntry(int seconds, int sequence)
    {
        this.state.LastResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/capture-measurement",
            new CaptureMeasurement(this.state.EntryId, sequence, "flightTime", MeasuredValue.Of(seconds)));
    }

    // Competitor-mode steps; wording avoids colliding with neighbouring bindings ("the entry", "the scorer tries").

    [When("^Pete configures (competitors-only|own-entry-only) capture$")]
    public async Task WhenPeteConfiguresCompetitorModeCapture(string mode)
    {
        var policyMode = mode == "competitors-only" ? CapturePolicyMode.CompetitorsOnly : CapturePolicyMode.OwnEntryOnly;
        this.state.LastResponse = await AuthApi.PostAsync(Pete, "/configure-capture-policy",
            new ConfigureCapturePolicy(this.state.CompetitionId, new CapturePolicy(policyMode, [])));
        this.state.LastResponse.EnsureSuccessStatusCode();
    }

    [When("^Tama withdraws as a competitor$")]
    public async Task WhenTamaWithdrawsAsACompetitor()
    {
        // Competitor 1 is Tama (the competition Given) — withdrawal never
        // closes (D6), so this runs under any configured mode.
        (await AuthApi.PostAsync(Pete, "/withdraw-competitor",
            new WithdrawCompetitor(this.state.CompetitionId, this.state.Competitors[0]))).EnsureSuccessStatusCode();
    }

    [When(@"^(Tama|FieldRig) tries to open an entry for competitor (\d+) in round (\d+), group (\d+)$")]
    public async Task WhenSomeoneTriesToOpenAnEntry(string who, int competitorOrdinal, int roundOrdinal, int groupOrdinal)
    {
        var token = who == "Tama" ? TestJwt.ForPerson(AuthActors.Competitor) : TestJwt.ForPerson(AuthActors.Unlinked);
        var groupId = await AuthApi.ResolveGroupIdAsync(Pete, this.state.CompetitionId.Value, roundOrdinal, groupOrdinal);
        this.state.LastResponse = await AuthApi.PostAsync(token, "/open-entry",
            new OpenEntry(this.state.CompetitionId, 0, roundOrdinal, 1, groupId, this.state.Competitors[competitorOrdinal - 1]));
    }

    [When(@"^Tama captures flightTime of (\d+) seconds on the other entry$")]
    public async Task WhenTamaCapturesFlightTimeOnTheOtherEntry(int seconds)
    {
        this.state.LastResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/capture-measurement",
            new CaptureMeasurement(this.state.OtherEntryId, 1, "flightTime", MeasuredValue.Of(seconds)));
    }

    [When(@"^Tama opens a reflight entry for their own competitor in round (\d+), group (\d+)$")]
    public async Task WhenTamaOpensAReflightEntryForTheirOwnCompetitor(int roundOrdinal, int groupOrdinal)
    {
        // A reflight-role open of the caller's own entry is allowed: the already-open guard only blocks Original opens
        // and the drawn check is relaxed for reflight roles, so a 200 here is the policy allowing.
        var groupId = await AuthApi.ResolveGroupIdAsync(Pete, this.state.CompetitionId.Value, roundOrdinal, groupOrdinal);
        this.state.OwnEntryId = await AuthApi.PostCommandAsync<EntryId>(
            TestJwt.ForPerson(AuthActors.Competitor), "/open-entry",
            new OpenEntry(this.state.CompetitionId, 0, roundOrdinal, 1, groupId, this.state.Competitors[0], Role: ReflightRole.Filler));
    }

    [When(@"^Tama opens flight (\d+) on their own entry$")]
    public async Task WhenTamaOpensFlightOnTheirOwnEntry(int sequence)
    {
        this.state.LastResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/open-flight", new OpenFlight(this.state.OwnEntryId, sequence));
        this.state.LastResponse.EnsureSuccessStatusCode();
    }

    [When(@"^Tama captures flightTime of (\d+) seconds on their own entry$")]
    public async Task WhenTamaCapturesFlightTimeOnTheirOwnEntry(int seconds)
    {
        this.state.LastResponse = await AuthApi.PostAsync(
            TestJwt.ForPerson(AuthActors.Competitor), "/capture-measurement",
            new CaptureMeasurement(this.state.OwnEntryId, 1, "flightTime", MeasuredValue.Of(seconds)));
    }

    // ----------------------------------------------------------------- Then

    [Then("^the capture is accepted$")]
    public void ThenTheCaptureIsAccepted() =>
        this.state.LastResponse!.IsSuccessStatusCode.Should().BeTrue(
            "the capture should be accepted, not {0}", this.state.LastResponse.StatusCode);

    [Then(@"^the response is 403 refusing with auth\.capturePolicy\.denied$")]
    public async Task ThenTheResponseIs403RefusingWithCapturePolicyDenied()
    {
        this.state.LastResponse!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.state.LastResponse)).Should().Be("auth.capturePolicy.denied");
    }

    [Then(@"^the response is 403 refusing with auth\.capturePolicy\.notOwnEntry$")]
    public async Task ThenTheResponseIs403RefusingWithCapturePolicyNotOwnEntry()
    {
        this.state.LastResponse!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.state.LastResponse)).Should().Be("auth.capturePolicy.notOwnEntry");
    }

    [Then(@"^the entry holds two flights with flightTimes (\d+) and (\d+)$")]
    public async Task ThenTheEntryHoldsTwoFlightsWithFlightTimes(int firstSequence, int secondSequence)
    {
        var entry = await EntryReader.LoadAsync(AuthAcceptanceFixture.EventStore, this.state.EntryId, TestContext.Current.CancellationToken);

        entry.Flights.Should().HaveCount(2);
        entry.Flights[0].Measurements.Should().ContainSingle(m => m.Metric == "flightTime")
            .Which.Value.Number.Should().Be(firstSequence);
        entry.Flights[1].Measurements.Should().ContainSingle(m => m.Metric == "flightTime")
            .Which.Value.Number.Should().Be(secondSequence);
    }

    // Closing, annulling and reopening are organiser rulings that must never gate a capture (NFR-4).
    // Reopen requires a Complete round, so the reopened scenario closes first.

    [When(@"^Pete closes round (\d+)$")]
    public async Task WhenPeteClosesRound(int roundOrdinal) =>
        (await AuthApi.PostAsync(Pete, "/complete-task-round",
            new CompleteTaskRound(this.state.CompetitionId, 0, roundOrdinal, 1))).EnsureSuccessStatusCode();

    [When(@"^Pete annuls round (\d+)$")]
    public async Task WhenPeteAnnulsRound(int roundOrdinal) =>
        (await AuthApi.PostAsync(Pete, "/annul-task-round",
            new AnnulTaskRound(this.state.CompetitionId, 0, roundOrdinal, 1, "The winch failed part-way through the group")))
            .EnsureSuccessStatusCode();

    [When(@"^Pete reopens round (\d+)$")]
    public async Task WhenPeteReopensRound(int roundOrdinal) =>
        (await AuthApi.PostAsync(Pete, "/reopen-task-round",
            new ReopenTaskRound(this.state.CompetitionId, 0, roundOrdinal, 1, "A late score arrived from the timing sheet")))
            .EnsureSuccessStatusCode();

    // The removed open mode travels as the raw string a client sends, and the stored write is placed by value,
    // so neither step names a member the enum may not define.

    [When(@"^Pete configures a capture-policy mode ""([^""]*)""$")]
    public async Task WhenPeteConfiguresACapturePolicyMode(string mode)
    {
        // The body is the typed command's with the mode overwritten by the client's string; binding decides if it names a mode.
        var body = JsonSerializer.SerializeToNode(
            new ConfigureCapturePolicy(this.state.CompetitionId, new CapturePolicy(CapturePolicyMode.OrganisersOnly, [])),
            ApiClient.Options)!;
        body["policy"]!["mode"] = mode;
        this.state.ConfigurationAttempts.Add(
            await AuthApi.PostRawJsonAsync(Pete, "/configure-capture-policy", body.ToJsonString()));
    }

    [Then("^both configurations are refused before the command runs$")]
    public void ThenBothConfigurationsAreRefusedBeforeTheCommandRuns()
    {
        this.state.ConfigurationAttempts.Should().HaveCount(2);
        var statuses = this.state.ConfigurationAttempts.Select(response => (int)response.StatusCode).ToList();
        statuses.Should().OnlyContain(
            code => code == statuses[0],
            "a mode that no longer binds must be refused exactly like one that never existed — got {0}", statuses);
        statuses[0].Should().Be(400, "the refusal is JSON binding's, before any command runs");
    }

    [When("^Pete stores a capture-policy configuration naming the removed mode$")]
    public async Task WhenPeteStoresACapturePolicyConfigurationNamingTheRemovedMode()
    {
        var stream = await AuthAcceptanceFixture.EventStore.ReadStreamAsync(
            this.state.CompetitionId.Value, 0, TestContext.Current.CancellationToken);
        stream.IsSuccess.Should().BeTrue();

        // The typed append can only write a member name, so the configuration is appended as OrganisersOnly and its stored
        // mode then overwritten with the removed mode's name, in the event row and the read-model summary the capture path reads.
        var appended = await AuthAcceptanceFixture.EventStore.AppendAsync(
            this.state.CompetitionId.Value,
            ExpectedVersion.Exact(stream.Value.Count),
            Actor.System,
            [new CapturePolicyConfigured(new CapturePolicy(CapturePolicyMode.OrganisersOnly, []), DateTimeOffset.UtcNow)],
            TestContext.Current.CancellationToken);
        appended.IsSuccess.Should().BeTrue(
            "storing the configuration must land: {0} {1}", appended.Code, appended.Message);

        var (connectionString, store) = await AuthAcceptanceFixture.StoreConnectionAsync();
        await StoredEventPatch.OverwriteCapturePolicyModeAsync(
            connectionString, store, this.state.CompetitionId.Value,
            storedMode: "OrganisersOnly", storedAs: "AnyRegisteredPerson",
            TestContext.Current.CancellationToken);
    }

    [When("^the competition is read back$")]
    public async Task WhenTheCompetitionIsReadBack() =>
        this.state.LastResponse = await AuthApi.GetAsync(Pete, new Uri($"/competition?id={this.state.CompetitionId.Value}", UriKind.RelativeOrAbsolute));

    [Then("^the stored competition reads successfully$")]
    public void ThenTheStoredCompetitionReadsSuccessfully() =>
        this.state.LastResponse!.IsSuccessStatusCode.Should().BeTrue(
            "a configuration naming a mode the model does not bind must never make the stream unreadable — got {0}",
            this.state.LastResponse.StatusCode);

    internal sealed record LinkSignInView(PersonId PersonId);
}

// A machine's sub has no |, so it resolves as client-credentials and is nobody until bound.
// Binding alone still refuses under the default policy: authority is configuration.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class IntegrationsSteps(CapturePolicyState state)
{
    private readonly CapturePolicyState state = state;
    private string machineClientId = AuthActors.MachineClientId;

    // ----------------------------------------------------------------- When

    [When("^the field-clock-rig client reads /who-am-i$")]
    public async Task WhenTheMachineClientReadsWhoAmI()
    {
        // A fresh client id: an earlier scenario may have bound the fixed one, and this one
        // needs an authenticated principal with no person.
        this.machineClientId = $"clock-rig-{Guid.NewGuid():N}";
        this.state.LastResponse = await AuthApi.GetAsync(TestJwt.ForMachine(this.machineClientId), new Uri("/who-am-i", UriKind.RelativeOrAbsolute));
    }

    [When(@"^the field-clock-rig client captures flightTime of (\d+) seconds on the entry$")]
    public async Task WhenTheMachineClientCapturesFlightTimeOnTheEntry(int seconds)
    {
        this.state.LastResponse = await AuthApi.PostAsync(TestJwt.ForMachine(), "/capture-measurement",
            new CaptureMeasurement(this.state.EntryId, 1, "flightTime", MeasuredValue.Of(seconds)));
    }

    [When("^Pete registers a person named (.+) and binds the machine identity to it$")]
    public async Task WhenPeteRegistersAPersonAndBindsTheMachineIdentity(string name)
    {
        // The (Provider, Subject) link is globally unique, so a later scenario adopts the
        // person an earlier one bound, found through /who-am-i.
        var whoAmI = await AuthApi.GetAsync(TestJwt.ForMachine(), new Uri("/who-am-i", UriKind.RelativeOrAbsolute));
        whoAmI.EnsureSuccessStatusCode();
        var view = await AuthApi.ReadAsync<WhoAmIView>(whoAmI);
        if (view.PersonId is { } alreadyBound)
        {
            this.state.MachinePersonId = alreadyBound;
            return;
        }

        var personId = await AuthApi.PostCommandAsync<PersonId>(
            TestJwt.ForPerson(AuthActors.Organiser), "/register-person",
            new RegisterPerson(name, new ContactDetails { Email = $"{AuthActors.MachineClientId}@example.com" }, null));

        (await AuthApi.PostAsync(
                TestJwt.ForPerson(AuthActors.Organiser), "/bind-identity",
                new BindIdentity(personId, "client-credentials", AuthActors.MachineClientId)))
            .EnsureSuccessStatusCode();

        this.state.MachinePersonId = personId;
    }

    // ----------------------------------------------------------------- Then

    [Then("^the machine is authenticated but linked to nobody and holds no roles$")]
    public async Task ThenTheMachineIsAuthenticatedButLinkedToNobody()
    {
        this.state.LastResponse!.EnsureSuccessStatusCode();
        var view = await AuthApi.ReadAsync<WhoAmIView>(this.state.LastResponse);

        view.IsAuthenticated.Should().BeTrue("a machine token is an authenticated principal (D12)");
        view.PersonId.Should().BeNull("the machine is nobody until an organiser binds it");
        view.Roles.Should().BeEmpty();
        view.Name.Should().Be(this.machineClientId);
    }

    // The machine token reads each Authenticated query: 200 with the competition's data, never 403.

    [When("^the machine client reads the competition$")]
    public async Task WhenTheMachineClientReadsTheCompetition() =>
        this.state.LastResponse = await AuthApi.GetAsync(
            TestJwt.ForMachine(), new Uri($"/competition?id={this.state.CompetitionId.Value}", UriKind.RelativeOrAbsolute));

    [Then("^the machine reads the competition$")]
    public async Task ThenTheMachineReadsTheCompetition() =>
        await ThenTheMachineReadsDataAsync("the competition");

    [When("^the machine client reads the competition roster$")]
    public async Task WhenTheMachineClientReadsTheCompetitionRoster() =>
        this.state.LastResponse = await AuthApi.GetAsync(
            TestJwt.ForMachine(), new Uri($"/competition-roster?competitionRef={this.state.CompetitionId.Value}", UriKind.RelativeOrAbsolute));

    [Then("^the machine reads the roster$")]
    public async Task ThenTheMachineReadsTheRoster()
    {
        this.state.LastResponse!.EnsureSuccessStatusCode();
        var view = await AuthApi.ReadAsync<CompetitionRosterView>(this.state.LastResponse);

        view.CompetitionRef.Should().Be(this.state.CompetitionId);
        view.Entries.Should().NotBeEmpty("the Background registered two competitors — the roster carries them");
    }

    [When("^the machine client reads the draw matrix$")]
    public async Task WhenTheMachineClientReadsTheDrawMatrix() =>
        this.state.LastResponse = await AuthApi.GetAsync(
            TestJwt.ForMachine(), new Uri($"/draw-matrix?competitionRef={this.state.CompetitionId.Value}", UriKind.RelativeOrAbsolute));

    [Then("^the machine reads the draw matrix$")]
    public async Task ThenTheMachineReadsTheDrawMatrix() =>
        await ThenTheMachineReadsDataAsync("the draw matrix");

    [When("^the machine client reads a task-round recording$")]
    public async Task WhenTheMachineClientReadsATaskRoundRecording() =>
        this.state.LastResponse = await AuthApi.GetAsync(
            TestJwt.ForMachine(),
            new Uri($"/task-round-recording?competitionRef={this.state.CompetitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute));

    [Then("^the machine reads the task-round recording$")]
    public async Task ThenTheMachineReadsTheTaskRoundRecording() =>
        await ThenTheMachineReadsDataAsync("the task-round recording");

    private async Task ThenTheMachineReadsDataAsync(string what)
    {
        this.state.LastResponse!.StatusCode.Should().Be(HttpStatusCode.OK, $"the machine actor is authenticated — {what} is a D4 Authenticated query, not 403");
        (await this.state.LastResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().NotBeEmpty($"{what} returns data");
    }

    private sealed record WhoAmIView(bool IsAuthenticated, PersonId? PersonId, IReadOnlyList<PersonRole> Roles, string? Name);
}

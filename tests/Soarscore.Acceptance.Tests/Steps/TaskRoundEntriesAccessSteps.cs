// Any signed-in caller may read a task-round's entries, an anonymous one may not. Tama
// holds a competitor here and FieldRig no role.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Queries.Entries;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class TaskRoundEntriesAccessSteps(CapturePolicyState state, RefusedReadState refusal)
{
    private readonly CapturePolicyState state = state;

    private HttpResponseMessage? response;

    private string PathFor(int roundOrdinal) =>
        $"/task-round-entries?competitionRef={this.state.CompetitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1";

    [When(@"^(Tama|FieldRig) reads the entries of round (\d+)'s task-round$")]
    public async Task WhenThePersonaReadsTheEntriesOfRoundsTaskRound(string persona, int roundOrdinal)
    {
        var token = TestJwt.ForPerson(persona == "Tama" ? AuthActors.Competitor : AuthActors.Unlinked);
        this.response = await AuthApi.GetAsync(token, new Uri(PathFor(roundOrdinal), UriKind.Relative));
    }

    [When(@"^an anonymous caller reads the entries of round (\d+)'s task-round$")]
    public async Task WhenAnAnonymousCallerReadsTheEntriesOfRoundsTaskRound(int roundOrdinal)
    {
        refusal.Response = await AuthApi.GetAnonymousAsync(PathFor(roundOrdinal));
    }

    [Then("^the read returns that entry$")]
    public async Task ThenTheReadReturnsThatEntry()
    {
        var body = await this.response!.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
        this.response.StatusCode.Should().Be(HttpStatusCode.OK, body);

        var entries = await AuthApi.ReadAsync<List<EntryView>>(this.response);
        entries.Should().ContainSingle().Which.Id.Should().Be(this.state.EntryId);
    }

    [Then("^the read is refused as not signed in$")]
    public async Task ThenTheReadIsRefusedAsNotSignedIn()
    {
        refusal.Response!.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemTitleAsync(refusal.Response)).Should().Be("auth.notAuthenticated");
    }
}

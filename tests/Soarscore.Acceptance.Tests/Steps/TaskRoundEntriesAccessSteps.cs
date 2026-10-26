// kanban/in-progress/ui_task-round-entries-read.md — the access half of
// Features/CapturingAScore.feature's task-round read: anyone signed in may
// read a task-round's entries (the authenticated-by-default query policy, like
// GET /entry); an anonymous caller may not. Driven over real HTTP against the
// mock-mode factory, on the competition and entry CapturePolicySteps' shared
// Givens build (context-injected through CapturePolicyState) — Tama holds a
// competitor there, FieldRig holds no role at all.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Queries.Entries;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class TaskRoundEntriesAccessSteps(CapturePolicyState state)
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
        this.response = await AuthApi.GetAnonymousAsync(PathFor(roundOrdinal));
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
        this.response!.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.notAuthenticated");
    }
}

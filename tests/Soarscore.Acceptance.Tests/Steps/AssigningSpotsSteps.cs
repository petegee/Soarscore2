// Steps for AssigningSpots.feature, reusing the draw Givens. Wording differs from other Steps
// because Reqnroll matches assembly-wide; F5J MinPerGroup 6 gives exactly one group.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class AssigningSpotsSteps(DrawAcceptanceState state)
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private readonly DrawAcceptanceState state = state;

    // The spot coordinates are fixed by the shared Givens' composition: one
    // drawn round, F5J's single task per round, one group of six.
    private const int PhaseOrdinal = 0; // Phases.Length at draw time (see CapturingAScoreSteps)
    private const int RoundOrdinal = 1; // rounds and task-rounds are 1-based
    private const int TaskRoundOrdinal = 1;

    private EntryId entryId;
    private HttpResponseMessage? rawResponse;

    // Set by every successful assignment, read by the fresh-group Then: the
    // redraw must mint a new GroupId, not resurrect the assigned one.
    private GroupId? lastAssignedGroupId;

    // Whole replacement: the same command, and the second mapping wins.
    [When("^the contest director assigns the group's field spots ([0-9, ]+)$")]
    [When("^the contest director re-assigns the group's field spots ([0-9, ]+)$")]
    public async Task WhenTheContestDirectorAssignsTheGroupsFieldSpots(string csvSpots)
    {
        ArgumentNullException.ThrowIfNull(csvSpots);
        await AssignAsync(Parse(csvSpots));
    }

    // The refusal variant: the raw response is held for its Then to inspect,
    // mirroring the "tries to reject" pair in AcceptingTheDrawSteps.
    [When("^the contest director tries to assign the group's field spots ([0-9, ]+)$")]
    public async Task WhenTheContestDirectorTriesToAssignTheGroupsFieldSpots(string csvSpots)
    {
        ArgumentNullException.ThrowIfNull(csvSpots);
        var (groupId, spots) = await BuildAssignmentAsync(Parse(csvSpots));
        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/assign-group-spots", new AssignGroupSpots(this.state.CompetitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, groupId, spots));
    }

    [When(@"^the scorer opens an entry for competitor (\d+) in the drawn group$")]
    public async Task WhenTheScorerOpensAnEntryForCompetitorInTheDrawnGroup(int competitorOrdinal)
    {
        var groupId = await ResolveGroupIdAsync();
        this.entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry",
            new OpenEntry(this.state.CompetitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, groupId, Competitor(competitorOrdinal)));
    }

    [When("^the scorer opens the entry's flight$")]
    public async Task WhenTheScorerOpensTheEntrysFlight() =>
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(this.entryId));

    [When(@"^the scorer captures a flight time of (\d+) seconds$")]
    public async Task WhenTheScorerCapturesAFlightTimeOfSeconds(int seconds) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement",
            new CaptureMeasurement(this.entryId, 1, "flightTime", MeasuredValue.Of(seconds)));

    // The view orders by spot whatever order the command gave; both are asserted.
    [Then("^the recording view shows the group's field spots ([0-9, ]+) held by competitors ([0-9, ]+) in spot order$")]
    public async Task ThenTheRecordingViewShowsTheFieldSpotsInSpotOrder(string csvSpots, string csvCompetitors)
    {
        ArgumentNullException.ThrowIfNull(csvSpots);
        ArgumentNullException.ThrowIfNull(csvCompetitors);
        var spots = Parse(csvSpots);
        var competitors = Parse(csvCompetitors);

        var group = await RecordingGroupAsync();

        group.Spots.Select(s => s.Spot).Should().Equal(spots);
        group.Spots.Select(s => s.CompetitorRef).Should().Equal(competitors.Select(Competitor));
    }

    // Unassigned is a fact, not a gap (D2): empty means unassigned, and no
    // spot may be inferred from the draw's sequence position to fill it.
    [Then("^the recording view shows the group with no field spots assigned$")]
    public async Task ThenTheRecordingViewShowsTheGroupWithNoFieldSpotsAssigned()
    {
        var group = await RecordingGroupAsync();

        group.Spots.Should().BeEmpty();
    }

    // The redraw mints new GroupIds, so the old assignment died with the old phase.
    [Then("^the recording view shows a fresh, unassigned group where the assignment was$")]
    public async Task ThenTheRecordingViewShowsAFreshUnassignedGroupWhereTheAssignmentWas()
    {
        this.lastAssignedGroupId.HasValue.Should().BeTrue("a spot assignment must have been made earlier in the scenario");

        var group = await RecordingGroupAsync();

        group.GroupRef.Should().NotBe(this.lastAssignedGroupId!.Value);
    }

    [Then("^the assignment is refused because a withdrawn competitor is not a live member of the group$")]
    public async Task ThenTheAssignmentIsRefusedBecauseAWithdrawnCompetitorIsNotALiveMemberOfTheGroup()
    {
        this.rawResponse!.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await ReadProblemTitleAsync(this.rawResponse)).Should().Be("assignSpots.competitorNotInGroup");
    }

    // Scenario 5's NFR-4 guard, first half: the EXISTING capture path stored
    // the flight on the unassigned group's entry, unchanged by spots.
    [Then(@"^the captured flight reads back with a flight time of (\d+) seconds$")]
    public async Task ThenTheCapturedFlightReadsBackWithAFlightTimeOfSeconds(int seconds)
    {
        var entry = await EntryReader.LoadAsync(AcceptanceFixture.EventStore, this.entryId, TestContext.Current.CancellationToken);

        entry.Flights.Should().ContainSingle();
        entry.Flights[0].Measurements.Should().ContainSingle(m => m.Metric == "flightTime");
        entry.Flights[0].Measurements[0].Value.Should().Be(MeasuredValue.Of(seconds));
    }

    // The capture shows in the usual bucketing while Spots stays empty.
    [Then(@"^the recording view shows competitor (\d+) as recorded$")]
    public async Task ThenTheRecordingViewShowsCompetitorAsRecorded(int competitorOrdinal)
    {
        var group = await RecordingGroupAsync();

        group.NotRecordedCompetitorRefs.Should().NotContain(Competitor(competitorOrdinal));
    }

    // ------------------------------------------------------------ helpers

    private async Task AssignAsync(IReadOnlyList<int> spots)
    {
        var (groupId, payload) = await BuildAssignmentAsync(spots);

        var assigned = await ApiClient.PostCommandAsync<GroupId>(
            Client, "/assign-group-spots",
            new AssignGroupSpots(this.state.CompetitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, groupId, payload));

        assigned.Should().Be(groupId); // ICommand<GroupId>: names the group it assigned

        this.lastAssignedGroupId = groupId;
    }

    // Assigns the complete mapping: the i-th spot to the i-th competitor. The group id is resolved
    // fresh, since a redraw mints new ones.
    private async Task<(GroupId GroupId, IReadOnlyList<GroupSpot> Spots)> BuildAssignmentAsync(IReadOnlyList<int> spots)
    {
        var groupId = await ResolveGroupIdAsync();
        var payload = spots.Select((spot, i) => new GroupSpot(this.state.Competitors[i], spot)).ToList();
        return (groupId, payload);
    }

    private CompetitorId Competitor(int ordinal) => this.state.Competitors[ordinal - 1];

    private static List<int> Parse(string csv) =>

        // Reqnroll's default binding culture is en-US, but the parse is
        // explicit so the step text's list never depends on host culture.
        [.. csv.Split(',').Select(s => int.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture))];

    private async Task<GroupId> ResolveGroupIdAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.state.CompetitionId.Value}", UriKind.RelativeOrAbsolute));

        return view.Competition.Phases.Single()
            .Rounds.Single(r => r.Ordinal == RoundOrdinal)
            .TaskRounds.Single()
            .Groups.Single(g => g.Ordinal == 1).Id;
    }

    private async Task<GroupRecordingView> RecordingGroupAsync()
    {
        var recording = await ApiClient.GetAsync<TaskRoundRecordingView>(
            Client,
            new Uri($"/task-round-recording?competitionRef={this.state.CompetitionId.Value}&phaseOrdinal={PhaseOrdinal}&roundOrdinal={RoundOrdinal}&taskRoundOrdinal={TaskRoundOrdinal}", UriKind.RelativeOrAbsolute));

        return recording.Groups.Should().ContainSingle().Subject;
    }

    private static async Task<string> ReadProblemTitleAsync(HttpResponseMessage response)
    {
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return document.RootElement.GetProperty("title").GetString()!;
    }
}

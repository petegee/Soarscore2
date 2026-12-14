// The Director is Pete (Organiser) and Tama is a competitor outside the competition.
// The list is read from GET /competition-penalties.

using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class PenaltyListSteps
{
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

    private const decimal FlightTime = 170m;

    private static string Pete => TestJwt.ForPerson(AuthActors.Organiser);

    private static string Tama => TestJwt.ForPerson(AuthActors.Competitor);

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private readonly Dictionary<int, GroupId> groupByRound = [];
    private readonly Dictionary<CompetitorId, EntryId> entryIdByCompetitor = [];

    private HttpResponseMessage? response;
    private List<CompetitionPenaltyView>? directorList;

    // ---------------------------------------------------------------- Given: competition and flying

    [Given("^the penalty list competition is set up on the F3K class with six pilots drawn into round 1$")]
    public Task GivenThePenaltyListCompetitionIsSetUp() => SetUpAsync(1, null);

    [Given("^the penalty list competition is set up on the F3K class with six pilots drawn into three rounds$")]
    public Task GivenThePenaltyListCompetitionIsSetUpWithThreeRounds() => SetUpAsync(3, null);

    [Given(@"^the penalty list competition is set up on the F3K class with six pilots, pilots 2 and 5 both named ""([^""]*)"", drawn into round 1$")]
    public Task GivenThePenaltyListCompetitionIsSetUpWithTwoSameNamedPilots(string sharedName) => SetUpAsync(1, sharedName);

    // A phase needs a different task every round; the last round is always Task C, the one flown.
    private static string[] DrawnTasks(int rounds) => [.. new[] { "A", "B", "C" }[^rounds..]];

    private async Task SetUpAsync(int rounds, string? sharedName)
    {
        var contentHash = await AuthApi.PostCommandAsync<string>(Pete, "/publish-class-definition", new PublishClassDefinition(F3KDefinition));
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            Pete,
            "/create-competition",
            new CreateCompetition($"Penalty List {slug}", "Taupo", new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 8), contentHash));

        foreach (var i in Enumerable.Range(0, 6))
        {
            var personId = await AuthApi.PostCommandAsync<PersonId>(
                Pete, "/register-person",
                new RegisterPerson(sharedName is not null && i is 1 or 4 ? sharedName : $"Pilot {i + 1}", new ContactDetails { Email = $"penalty-list-{slug}-{i}@soarscore.test" }, null));
            this.competitors.Add(await AuthApi.PostCommandAsync<CompetitorId>(
                Pete, "/register-competitor", new RegisterCompetitor(this.competitionId, personId)));
        }

        // Task C is the three-launch all-flights task of the F3K corpus class.
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/draw-phase", new DrawPhase(this.competitionId, rounds, DrawnTasks(rounds)));
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/accept-draw", new AcceptDraw(this.competitionId));

        var view = await GetAsync<CompetitionView>($"/competition?id={this.competitionId.Value}");
        foreach (var round in view.Competition.Phases.Single().Rounds)
        {
            var group = round.TaskRounds.Single().Groups.Single();
            group.CompetitorRefs.Should().HaveCount(6);
            this.groupByRound[round.Ordinal] = group.Id;
        }
    }

    [Given(@"^pilot (\d+) has flown flights ([\d, and]+?) in round (\d+) of the penalty list competition$")]
    public async Task GivenPilotHasFlownFlightsInRound(int pilot, string flightList, int round)
    {
        var competitorRef = this.competitors[pilot - 1];
        foreach (var sequence in ParseFlightList(flightList))
        {
            await FlyAsync(competitorRef, round, sequence);
        }
    }

    // ---------------------------------------------------------------- Given: recordings

    [Given(@"^the Contest Director has recorded a declared ""([^""]*)"" penalty against pilot (\d+) in the penalty list competition$")]
    public async Task GivenTheContestDirectorHasRecordedADeclaredPenalty(string infractionType, int pilot)
    {
        var recorded = await AuthApi.PostAsync(
            Pete,
            "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, infractionType, PenaltyScope.Competition, this.competitors[pilot - 1],
                new TaskRoundCoordinate(0, 1, 1), "the contest director"));
        recorded.IsSuccessStatusCode.Should().BeTrue("the Contest Director's declared penalty should be accepted");
    }

    [Given(@"^the Contest Director has recorded a discretionary deduction of (\d+) points against pilot (\d+) with the reason ""([^""]*)"" in the penalty list competition$")]
    public async Task GivenTheContestDirectorHasRecordedADiscretionaryDeduction(decimal points, int pilot, string reason)
    {
        var recorded = await AuthApi.PostAsync(
            Pete,
            "/record-discretionary-penalty",
            new RecordDiscretionaryPenalty(
                this.competitionId, this.competitors[pilot - 1], null,
                new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), reason, "the contest director"));
        recorded.IsSuccessStatusCode.Should().BeTrue("the Contest Director's discretionary deduction should be accepted");
    }

    [Given(@"^the Contest Director has recorded a flight penalty ""([^""]*)"" on flight (\d+) of pilot (\d+) in the penalty list competition$")]
    public async Task GivenTheContestDirectorHasRecordedAFlightPenalty(string infractionType, int flight, int pilot)
    {
        var entryId = this.entryIdByCompetitor[this.competitors[pilot - 1]];
        var recorded = await AuthApi.PostAsync(
            Pete,
            "/record-entry-penalty",
            new RecordEntryPenalty(entryId, infractionType, PenaltyScope.Flight, flight, "the contest director"));
        recorded.IsSuccessStatusCode.Should().BeTrue("the Contest Director's flight penalty should be accepted");
    }

    [Given(@"^the Contest Director has zeroed round 2 for pilot (\d+) with the reason ""([^""]*)"" in the penalty list competition$")]
    public async Task GivenTheContestDirectorHasZeroedRound2(int pilot, string reason)
    {
        var recorded = await AuthApi.PostAsync(
            Pete,
            "/record-discretionary-penalty",
            new RecordDiscretionaryPenalty(
                this.competitionId, this.competitors[pilot - 1], new TaskRoundCoordinate(0, 2, 1),
                new PenaltyEffectSpec(PenaltyEffect.ZeroRound), reason, "the contest director"));
        recorded.IsSuccessStatusCode.Should().BeTrue("the Contest Director's task-round zero should be accepted");
    }

    // ---------------------------------------------------------------- When: listing

    [When("^the Contest Director lists the penalties of the penalty list competition$")]
    public async Task WhenTheContestDirectorListsThePenalties()
    {
        this.response = await AuthApi.GetAsync(Pete, ListUri());
        this.response.StatusCode.Should().Be(HttpStatusCode.OK);
        this.directorList = await AuthApi.ReadAsync<List<CompetitionPenaltyView>>(this.response);
    }

    [When("^Tama lists the penalties of the penalty list competition$")]
    public async Task WhenTamaListsThePenalties() =>
        this.response = await AuthApi.GetAsync(Tama, ListUri());

    [When("^an anonymous caller lists the penalties of the penalty list competition$")]
    public async Task WhenAnAnonymousCallerListsThePenalties() =>
        this.response = await AuthApi.GetAnonymousAsync($"/competition-penalties?id={this.competitionId.Value}");

    [When("^the Contest Director lists the penalties of a competition that does not exist$")]
    public async Task WhenTheContestDirectorListsAnUnknownCompetition() =>
        this.response = await AuthApi.GetAsync(
            Pete, new Uri($"/competition-penalties?id={Guid.NewGuid()}", UriKind.Relative));

    // ---------------------------------------------------------------- Then

    [Then("^the list holds three penalties, one for each recording$")]
    public void ThenTheListHoldsThreePenalties()
    {
        var list = Listed();
        list.Should().HaveCount(3);
        list.Should().ContainSingle(r =>
            r.Competitor == "Pilot 2 (#2)" && r.Scope == PenaltyScope.Competition && r.InfractionType == "safetyAreaObjectContact");
        list.Should().ContainSingle(r =>
            r.Competitor == "Pilot 1 (#1)" && r.Effect == PenaltyEffect.DeductPoints && r.Amount == 250m);
        list.Should().ContainSingle(r =>
            r.Competitor == "Pilot 1 (#1)" && r.Scope == PenaltyScope.Flight && r.FlightSequence == 2 && r.InfractionType == "safetyAreaObjectContact");
    }

    [Then(@"^the only row names ""([^""]*)"", the effect ""([^""]*)"", the amount (\d+), the reason ""([^""]*)"" and the recorder ""([^""]*)""$")]
    public void ThenTheOnlyRowNamesADiscretionaryDeduction(string competitor, string effect, decimal amount, string reason, string recorder)
    {
        var row = Listed().Should().ContainSingle().Which;
        row.Competitor.Should().Be(competitor);
        row.Scope.Should().Be(PenaltyScope.Competition);
        row.InfractionType.Should().BeNull("a discretionary penalty names no declared infraction");
        row.Effect.Should().Be(Enum.Parse<PenaltyEffect>(effect));
        row.Amount.Should().Be(amount);
        row.Reason.Should().Be(reason);
        row.By.Should().Be(recorder);
        row.FlightSequence.Should().BeNull();
    }

    [Then(@"^the only row names ""([^""]*)"" on flight (\d+)$")]
    public void ThenTheOnlyRowNamesAFlightPenalty(string competitor, int flight)
    {
        var row = Listed().Should().ContainSingle().Which;
        row.Competitor.Should().Be(competitor);
        row.Scope.Should().Be(PenaltyScope.Flight);
        row.FlightSequence.Should().Be(flight);
        row.InfractionType.Should().Be("safetyAreaObjectContact");
        row.Amount.Should().BeNull("an infraction row shows no amount");
    }

    [Then(@"^the only row is for pilot (\d+) in task-round (\d+)\.(\d+)\.(\d+)$")]
    public void ThenTheOnlyRowIsForPilotInTaskRound(int pilot, int phase, int round, int taskRound)
    {
        var row = Listed().Should().ContainSingle().Which;
        row.CompetitorRef.Should().Be(this.competitors[pilot - 1]);
        row.TaskRound.Should().Be(new TaskRoundCoordinate(phase, round, taskRound));
    }

    [Then(@"^the only row is for pilot (\d+) and names no task-round$")]
    public void ThenTheOnlyRowNamesNoTaskRound(int pilot)
    {
        var row = Listed().Should().ContainSingle().Which;
        row.CompetitorRef.Should().Be(this.competitors[pilot - 1]);
        row.TaskRound.Should().BeNull();
    }

    [Then(@"^the two rows are both labelled ""([^""]*)"" and are for pilots 2 and 5$")]
    public void ThenTheTwoRowsAreToldApartById(string label)
    {
        var list = Listed();
        list.Should().HaveCount(2);
        list.Select(r => r.Competitor).Should().OnlyContain(c => c.StartsWith(label, StringComparison.Ordinal));
        list.Select(r => r.CompetitorRef).Should().BeEquivalentTo([this.competitors[1], this.competitors[4]]);
    }

    [Then("^Tama's list is the same as the Contest Director's list$")]
    public async Task ThenTamasListIsTheSameAsTheDirectorsList()
    {
        this.response.Should().NotBeNull("Tama listed the penalties");
        this.response!.StatusCode.Should().Be(HttpStatusCode.OK);
        var tamas = await AuthApi.ReadAsync<List<CompetitionPenaltyView>>(this.response);
        tamas.Should().NotBeEmpty("the discretionary deduction is on the list");
        tamas.Should().Equal(this.directorList!, "any signed-in caller reads the same list");
    }

    [Then("^the list is empty$")]
    public void ThenTheListIsEmpty() =>
        Listed().Should().BeEmpty();

    [Then("^the listing is refused as not signed in$")]
    public async Task ThenTheListingIsRefusedAsNotSignedIn()
    {
        this.response.Should().NotBeNull("an anonymous caller made the read");
        this.response!.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be("auth.notAuthenticated");
    }

    [Then(@"^the listing is refused with defect ""([^""]*)""$")]
    public async Task ThenTheListingIsRefusedWithDefect(string defect)
    {
        this.response.Should().NotBeNull("the Contest Director made the read");
        this.response!.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AuthApi.ProblemTitleAsync(this.response)).Should().Be(defect);
    }

    // ---------------------------------------------------------------- helpers

    private List<CompetitionPenaltyView> Listed()
    {
        this.directorList.Should().NotBeNull("the Contest Director listed the penalties");
        return this.directorList!;
    }

    private Uri ListUri() => new($"/competition-penalties?id={this.competitionId.Value}", UriKind.Relative);

    private static ImmutableArray<int> ParseFlightList(string flightList) =>
        [.. DigitsRegex.Matches(flightList).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitsRegex { get; }

    private async Task FlyAsync(CompetitorId competitorRef, int round, int sequence)
    {
        if (!this.entryIdByCompetitor.TryGetValue(competitorRef, out var entryId))
        {
            entryId = await AuthApi.PostCommandAsync<EntryId>(
                Pete, "/open-entry", new OpenEntry(this.competitionId, 0, round, 1, this.groupByRound[round], competitorRef));
            this.entryIdByCompetitor[competitorRef] = entryId;
        }

        await AuthApi.PostCommandAsync<EntryId>(Pete, "/open-flight", new OpenFlight(entryId, sequence));
        await AuthApi.PostCommandAsync<EntryId>(
            Pete, "/capture-measurement", new CaptureMeasurement(entryId, sequence, "flightTime", MeasuredValue.Of(FlightTime)));
    }

    private static async Task<T> GetAsync<T>(string url)
    {
        var response = await AuthApi.GetAsync(Pete, new Uri(url, UriKind.Relative));
        response.EnsureSuccessStatusCode();
        return await AuthApi.ReadAsync<T>(response);
    }
}

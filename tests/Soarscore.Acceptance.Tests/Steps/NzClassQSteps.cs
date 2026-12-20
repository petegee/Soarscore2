// Every phrase says "Class Q" so it cannot collide with another feature's step.

using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class NzClassQSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private const string Director = "the contest director";

    // What the organiser chooses, bound for whichever of them the class declares.
    private static readonly Dictionary<string, decimal> OrganiserValues = new()
    {
        ["minPerGroup"] = 2m,
        ["flyoffSize"] = 2m,
        ["flyoffMinRounds"] = 1m,
    };

    private ClassDefinition definition = null!;
    private string contentHash = null!;
    private CompetitionId competitionId;
    private readonly Dictionary<string, CompetitorId> pilots = [];
    private HttpResponseMessage? refusedFinalisation;

    private sealed record Flown(decimal Seconds, decimal Height, bool Outside);

    // ---------------------------------------------------------------- Given

    [Given("^the NZ Class Q standard-format class is published$")]
    public async Task GivenTheClassIsPublished()
    {
        this.definition = SeedDefinitionLoader.Load("85f-nz-q-f5k.json");
        this.contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(this.definition));
    }

    [Given("^a Class Q competition with pilots (.+)$")]
    public async Task GivenACompetitionWithPilots(string names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition($"Class Q {slug}", "Taupo", new DateOnly(2026, 11, 14), new DateOnly(2026, 11, 15), this.contentHash));

        foreach (var name in Names(names))
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person",
                new RegisterPerson(name, new ContactDetails { Email = $"classq-{slug}-{name}@soarscore.test".ToLowerInvariant() }, null));
            this.pilots[name] = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }

        foreach (var parameter in this.definition.Parameters.Where(p => OrganiserValues.ContainsKey(p.Name)))
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/bind-parameter",
                new BindParameter(this.competitionId, parameter.Name, MeasuredValue.Of(OrganiserValues[parameter.Name]), Director));
        }
    }

    [Given("^the Class Q rounds are drawn as tasks (.+)$")]
    public async Task GivenTheRoundsAreDrawn(string tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        PrescribedRound[] rounds =
            [.. Names(tasks).Select(task => new PrescribedRound(task, [new PrescribedGroup([.. this.pilots.Values])]))];

        var response = await ApiClient.PostCommandRawAsync(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, rounds, Director));

        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue($"Class Q lets the organiser fly tasks {tasks}: {body}");
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    // ----------------------------------------------------------------- When

    [Given("^the Class Q rounds are flown, one flight a round launched at 60 m:$")]
    [When("^the Class Q rounds are flown, one flight a round launched at 60 m:$")]
    public async Task WhenTheRoundsAreFlownOneFlightEach(DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var row in table.Rows)
        {
            var round = int.Parse(row["round"], CultureInfo.InvariantCulture);
            foreach (var name in table.Header.Where(h => h != "round"))
            {
                await FlyAsync(name, round, [new Flown(decimal.Parse(row[name], CultureInfo.InvariantCulture), 60m, false)]);
            }
        }
    }

    [When(@"^Class Q round (\d+) is flown:$")]
    public async Task WhenARoundIsFlown(int round, DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var row in table.Rows)
        {
            Flown[] flights =
            [
                .. FlightRegex.Matches(row["flights"]).Select(m => new Flown(
                    decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    m.Groups[3].Success)),
            ];
            await FlyAsync(row["pilot"], round, flights);
        }
    }

    [Given(@"^Class Q rounds (\d+) to (\d+) are closed$")]
    [When(@"^Class Q rounds (\d+) to (\d+) are closed$")]
    public async Task WhenRoundsAreClosed(int first, int last)
    {
        foreach (var round in Enumerable.Range(first, last - first + 1))
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/complete-task-round", new CompleteTaskRound(this.competitionId, 0, round, 1));
        }
    }

    [When("^the Contest Director tries to finalise the Class Q competition with no reason$")]
    public async Task WhenTheDirectorTriesToFinaliseWithNoReason() =>
        this.refusedFinalisation = await ApiClient.PostCommandRawAsync(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, Director));

    [When(@"^the Contest Director finalises the Class Q competition because ""(.*)""$")]
    public async Task WhenTheDirectorFinalisesBecause(string reason) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, Director, reason));

    [When(@"^the Contest Director records the Class Q tie-break fly-off with (\w+) ahead of (\w+)$")]
    public async Task WhenTheDirectorRecordsTheFlyOff(string first, string second)
    {
        var shared = (await StandingAsync(first)).Placing;
        shared.Should().NotBeNull();
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-tie-break-outcome",
            new RecordTieBreakOutcome(
                this.competitionId, 0, new TieBreakFlyoff(),
                [new TieBreakOutcomePlacing(this.pilots[first], 1), new TieBreakOutcomePlacing(this.pilots[second], 2)],
                "Tie-break fly-off flown on Task B", Director));
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^(\w+)'s Class Q competition total is ([\d.]+)$")]
    public async Task ThenTheCompetitionTotalIs(string name, decimal total) =>
        (await StandingAsync(name)).Score.Should().Be(total);

    [Then(@"^(\w+) is placed (\d+) in the Class Q competition$")]
    public async Task ThenThePilotIsPlaced(string name, int place) =>
        (await StandingAsync(name)).Placing.Should().Be(place);

    [Then(@"^(\w+)'s Class Q round (\d+) task result is (\d+) and score is ([\d.]+)$")]
    public async Task ThenTheRoundResultIs(string name, int round, decimal result, decimal score)
    {
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(
            Client,
            new Uri($"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={round}&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute));
        var row = views.SelectMany(v => v.Results).Single(r => r.CompetitorRef == this.pilots[name]);

        row.PreNormalisationScore.Should().Be(result);
        row.RawScore.Should().Be(score);
    }

    [Then(@"^(\w+) and (\w+) await a Class Q tie-break fly-off$")]
    public async Task ThenThePairAwaitAFlyOff(string first, string second)
    {
        var tie = (await PendingAsync()).Ties.Should().ContainSingle().Subject;
        tie.CompetitorRefs.Should().BeEquivalentTo([this.pilots[first], this.pilots[second]]);
        tie.Directive.Should().BeOfType<TieBreakFlyoff>();
    }

    [Then("^the Class Q finalisation is refused because the class requires more distinct tasks flown$")]
    public async Task ThenFinalisationIsRefusedForTooFewTasks()
    {
        this.refusedFinalisation.Should().NotBeNull();
        this.refusedFinalisation!.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.refusedFinalisation.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.GetProperty("title").GetString().Should().Be("finalise.notEnoughTasks");
    }

    // NZ.7.8(cc)(i): three rounds, each a different task, so three rounds of Task B meet MinRounds only.
    [Then(@"^the Class Q result is declared with the reason ""(.*)"" and only the task minimum unmet: required 3, achieved 1$")]
    public async Task ThenTheResultIsDeclaredBelowTheTaskMinimum(string reason)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var finalisation = view.Competition.Finalisations.Should().ContainSingle().Subject;

        finalisation.BelowMinimumReason.Should().Be(reason);
        var unmet = finalisation.UnmetMinima.Should().ContainSingle().Subject;
        unmet.Minimum.Should().Be(ValidityMinimum.MinTasks);
        unmet.Required.Should().Be(3m);
        unmet.Achieved.Should().Be(1);

        foreach (var declared in finalisation.DeclaredResults)
        {
            var standing = await StandingAsync(this.pilots.Single(p => p.Value == declared.CompetitorRef).Key);
            declared.Aggregate.Should().Be(standing.Score);
            declared.Placing.Should().Be(standing.Placing);
        }
    }

    [Then("^no Class Q tie-break is awaited$")]
    public async Task ThenNoTieBreakIsAwaited() => (await PendingAsync()).Ties.Should().BeEmpty();

    // --------------------------------------------------------------- helpers

    private async Task FlyAsync(string name, int round, IReadOnlyList<Flown> flights)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var group = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == round).TaskRounds.Single().Groups.Single();

        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, round, 1, group.Id, this.pilots[name]));

        foreach (var (index, flight) in flights.Index())
        {
            var sequence = index + 1;
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
            await CaptureAsync(entryId, sequence, "flightTime", MeasuredValue.Of(flight.Seconds));
            await CaptureAsync(entryId, sequence, "launchAltitude", MeasuredValue.Of(flight.Height));
            if (flight.Outside)
                await CaptureAsync(entryId, sequence, "landedInLandingArea", MeasuredValue.Of(false));
        }
    }

    private static async Task CaptureAsync(EntryId entryId, int sequence, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, metric, value));

    private async Task<CompetitorFinalScoreView> StandingAsync(string name)
    {
        var view = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return view.Scores.Single(s => s.CompetitorRef == this.pilots[name]);
    }

    private async Task<PendingTieBreaksView> PendingAsync() =>
        await ApiClient.GetAsync<PendingTieBreaksView>(
            Client, new Uri($"/competition-pending-tie-breaks?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private static string[] Names(string list) =>
        list.Split([", ", " and "], StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"(\d+) s at (\d+) m( outside)?")]
    private static partial Regex FlightRegex { get; }
}

// kanban/completed/ui_task-round-entries-read.md — finish-story follow-up
// coverage (owner-approved) for Features/ReadingATaskRoundsEntries.feature:
//
//   - The OpenAPI acceptance criteria: /task-round-entries is published with a
//     typed EntryView[] response and its query parameters, and /entries and
//     /entry keep their pre-story request and response shapes. The pre-story
//     shapes pinned here are the ones the document served at 9831404 (the
//     story's start); neither EntrySummary nor EntryView changed in the story.
//     Same precedent as ProtectScoringTeamSteps' and
//     ServingTheTapeCatalogueSteps' OpenAPI Thens, but parsed as JSON rather
//     than substring-matched, so a shape change cannot hide.
//   - D5's data defect over the wire: an Entry the Competition cannot place
//     answers 500 with ProblemDetails title taskRoundEntries.inconsistent and
//     a defect naming that Entry. No command can produce such an Entry (the
//     write side refuses it), so the defective EntryOpened is appended
//     directly through AcceptanceFixture.EventStore — the second, direct
//     provider on the same database. Its inline entry_index projection
//     indexes the Entry exactly as the Api's own append would, so the Api's
//     read then finds it. The suite runs sequentially (Parallelism.cs), so on
//     SQLite this append never races the Api for the single writer.
//
// Step phrasings are deliberately distinct from CapturingAScoreSteps' — that
// class keeps its competition id private, so this feature builds its own.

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
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ReadingATaskRoundsEntriesSteps
{
    private const string InconsistentCode = "taskRoundEntries.inconsistent";

    private static HttpClient Client => AcceptanceFixture.Client;

    private JsonElement? apiDescription;
    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private EntryId defectiveEntryId;
    private GroupId undrawnGroupId;
    private HttpResponseMessage? read;

    // ---------------------------------------------------------------- Given

    [Given("^the API description the application publishes$")]
    public async Task GivenTheApiDescriptionTheApplicationPublishes()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        var response = await Client.GetAsync(new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        this.apiDescription = document.RootElement.Clone();
    }

    [Given(@"^an F5J competition with (\d+) registered competitors and a drawn preliminary phase of (\d+) rounds?$")]
    public async Task GivenAnF5JCompetitionWithRegisteredCompetitorsAndADrawnPreliminaryPhase(int count, int rounds)
    {
        var definition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        // Person.IsPlausibleEmail refuses whitespace, so the per-scenario
        // uniqueness slug is a bare hex guid.
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Task-round read {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client,
                "/register-person",
                new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = $"read-{slug}-{i}@example.com" }, null));
            this.competitors.Add(await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId)));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given(@"^a flight time recorded for competitor (\d+) in round (\d+), group (\d+)$")]
    public async Task GivenAFlightTimeRecordedForCompetitorInRoundGroup(int competitorOrdinal, int roundOrdinal, int groupOrdinal)
    {
        var groupId = await ResolveGroupIdAsync(roundOrdinal, groupOrdinal);

        // Phase ordinals are 0-based (the first phase drawn is Ordinal 0);
        // round, task-round and group ordinals are 1-based.
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupId, this.competitors[competitorOrdinal - 1]));
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, "flightTime", MeasuredValue.Of(412)));
    }

    [Given(@"^an entry stored for competitor (\d+) in round (\d+) against a group that round's task-round does not have$")]
    public async Task GivenAnEntryStoredAgainstAGroupThatRoundsTaskRoundDoesNotHave(int competitorOrdinal, int roundOrdinal)
    {
        // A real competition, a real coordinate and a registered competitor —
        // only the group is foreign, so the defect under test is exactly D5's
        // "group not found in its own task-round".
        this.undrawnGroupId = GroupId.New();
        await AppendEntryOpenedAsync(this.competitionId, roundOrdinal, this.undrawnGroupId, this.competitors[competitorOrdinal - 1]);
    }

    [Given("^an entry stored for a competition that does not exist$")]
    public async Task GivenAnEntryStoredForACompetitionThatDoesNotExist()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        this.competitionId = CompetitionId.New();
        await AppendEntryOpenedAsync(this.competitionId, 1, GroupId.New(), CompetitorId.New());
    }

    // ----------------------------------------------------------------- When

    [When(@"^the contest director reads the entries of round (\d+)'s task-round$")]
    public async Task WhenTheContestDirectorReadsTheEntriesOfRoundsTaskRound(int roundOrdinal)
    {
        this.read = await Client.GetAsync(
            new Uri($"/task-round-entries?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute),
            TestContext.Current.CancellationToken);
    }

    [When("^the contest director reads that competition's task-round entries$")]
    public async Task WhenTheContestDirectorReadsThatCompetitionsTaskRoundEntries() =>
        await WhenTheContestDirectorReadsTheEntriesOfRoundsTaskRound(1);

    // ----------------------------------------------------------------- Then

    [Then("^it describes the task-round read as a list of entry views for a competition, phase, round and task-round, with an optional group$")]
    public void ThenItDescribesTheTaskRoundReadAsAListOfEntryViews()
    {
        var get = Get("/task-round-entries");

        var items = OkSchema(get).GetProperty("items");
        OkSchema(get).GetProperty("type").GetString().Should().Be("array", "the read returns EntryView[] — a typed list, not an untyped body");
        items.GetProperty("$ref").GetString().Should().Be("#/components/schemas/EntryView",
            "each element is the same EntryView GET /entry returns, so the UI's generated type is shared");

        Parameters(get).Should().BeEquivalentTo(new Dictionary<string, bool>
        {
            ["CompetitionRef"] = true,
            ["PhaseOrdinal"] = true,
            ["RoundOrdinal"] = true,
            ["TaskRoundOrdinal"] = true,
            ["GroupRef"] = false,
        }, "the coordinate is required and the group filter optional (WI-2, D6)");
    }

    [Then("^it still describes the entries list as entry summaries and the single-entry read as one entry view$")]
    public void ThenItStillDescribesTheEntriesListAndTheSingleEntryRead()
    {
        // GET /entries — the pre-story shape: an EntrySummary[] filtered by a
        // required competition and optional coordinates.
        var entries = Get("/entries");
        OkSchema(entries).GetProperty("type").GetString().Should().Be("array");
        OkSchema(entries).GetProperty("items").GetProperty("$ref").GetString().Should().Be("#/components/schemas/EntrySummary",
            "/entries keeps returning summaries — the story added a route, it did not swap this one's shape (D2)");
        Parameters(entries).Should().BeEquivalentTo(new Dictionary<string, bool>
        {
            ["CompetitionRef"] = true,
            ["PhaseOrdinal"] = false,
            ["RoundOrdinal"] = false,
            ["TaskRoundOrdinal"] = false,
            ["GroupRef"] = false,
            ["CompetitorRef"] = false,
        });

        // GET /entry — the pre-story shape: one EntryView by required Id.
        var entry = Get("/entry");
        OkSchema(entry).GetProperty("$ref").GetString().Should().Be("#/components/schemas/EntryView");
        Parameters(entry).Should().BeEquivalentTo(new Dictionary<string, bool> { ["Id"] = true });

        // The component schemas both routes name, field for field as served
        // before the story (WI-1 moved the projection, not the view).
        SchemaFields("EntrySummary").Should().BeEquivalentTo(
            "id", "competitionRef", "phaseOrdinal", "roundOrdinal", "taskRoundOrdinal", "groupRef", "competitorRef", "role");
        SchemaFields("EntryView").Should().BeEquivalentTo(
            "id", "competitionRef", "phaseOrdinal", "roundOrdinal", "taskRoundOrdinal", "groupRef", "competitorRef", "role",
            "countsForRoundOrdinal", "reason", "annulment", "flights");
    }

    [Then("^the read fails as an inconsistent task-round, naming the misplaced entry and its group$")]
    public async Task ThenTheReadFailsNamingTheMisplacedEntryAndItsGroup()
    {
        var defects = await InconsistentDefectsAsync();

        defects.Should().Contain(
            d => d.Contains(this.defectiveEntryId.Value.ToString(), StringComparison.OrdinalIgnoreCase)
                && d.Contains(this.undrawnGroupId.Value.ToString(), StringComparison.OrdinalIgnoreCase),
            "the defect must name the Entry and the group its task-round does not have (D5)");
    }

    [Then("^the read fails as an inconsistent task-round, naming the orphaned entry$")]
    public async Task ThenTheReadFailsNamingTheOrphanedEntry()
    {
        var defects = await InconsistentDefectsAsync();

        defects.Should().Contain(
            d => d.Contains(this.defectiveEntryId.Value.ToString(), StringComparison.OrdinalIgnoreCase),
            "the defect must name the Entry whose Competition has no stream (D5)");
    }

    // -------------------------------------------------------------- helpers

    private async Task AppendEntryOpenedAsync(CompetitionId competitionRef, int roundOrdinal, GroupId groupRef, CompetitorId competitorRef)
    {
        this.defectiveEntryId = EntryId.New();
        var appended = await AcceptanceFixture.EventStore.AppendAsync(
            this.defectiveEntryId.Value,
            ExpectedVersion.NoStream,
            Actor.System,
            [new EntryOpened(this.defectiveEntryId, competitionRef, 0, roundOrdinal, 1, groupRef, competitorRef, ReflightRole.Original, DateTimeOffset.UtcNow)],
            TestContext.Current.CancellationToken);
        appended.IsSuccess.Should().BeTrue($"seeding the defective Entry must land: {appended.Code} {appended.Message}");
    }

    /// <summary>
    /// Asserts the read was refused as a 500 data defect with the
    /// taskRoundEntries.inconsistent title — not a 400 (blaming the caller),
    /// not a 404, and not a 200 partial list — and returns each defect's
    /// serialised text for the caller to look for the Entry it names.
    /// </summary>
    private async Task<List<string>> InconsistentDefectsAsync()
    {
        this.read.Should().NotBeNull("the When step must have read the task-round first");
        var body = await this.read!.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        this.read.StatusCode.Should().Be(HttpStatusCode.InternalServerError, body);

        using var problem = JsonDocument.Parse(body);
        problem.RootElement.GetProperty("title").GetString().Should().Be(InconsistentCode, body);

        var defects = problem.RootElement.GetProperty("defects").EnumerateArray().ToList();
        defects.Should().NotBeEmpty("the failure carries a Defect per Entry it could not place: {0}", body);
        defects.Should().OnlyContain(
            d => d.GetProperty("code").GetString() == InconsistentCode, body);
        return [.. defects.Select(d => d.GetRawText())];
    }

    private JsonElement Get(string path)
    {
        this.apiDescription.Should().NotBeNull("the Given step must have fetched the API description first");
        this.apiDescription!.Value.GetProperty("paths").TryGetProperty(path, out var item)
            .Should().BeTrue($"{path} must be published in /openapi/v1.json");
        return item.GetProperty("get");
    }

    private static JsonElement OkSchema(JsonElement operation) =>
        operation.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");

    private static Dictionary<string, bool> Parameters(JsonElement operation) =>
        operation.GetProperty("parameters").EnumerateArray().ToDictionary(
            p => p.GetProperty("name").GetString()!,
            p => p.TryGetProperty("required", out var required) && required.GetBoolean());

    private string[] SchemaFields(string schema) =>
        [.. this.apiDescription!.Value.GetProperty("components").GetProperty("schemas")
            .GetProperty(schema).GetProperty("properties").EnumerateObject().Select(p => p.Name)];

    private async Task<GroupId> ResolveGroupIdAsync(int roundOrdinal, int groupOrdinal)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal)
            .TaskRounds.Single().Groups.Single(g => g.Ordinal == groupOrdinal).Id;
    }
}

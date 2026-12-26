// The prescribed-draw path over real HTTP. Step text is distinct, since a regex shared by
// two bindings is ambiguous; optional round/task columns cover both phase shapes.

using System.Net;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class PrescribingADrawSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    // PrescribedBy is a self-declared CD name, required so the log can tell a prescribed
    // draw from a generated one.
    private const string CdName = "Test CD";

    private string? classContentHash;
    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private List<string> namedTaskRefs = [];
    private HttpResponseMessage? rawResponse;

    // ---------------------------------------------------------------- Given

    [Given("^a published (.+) rulebook for prescribed drawing$")]
    public async Task GivenAPublishedRulebookForPrescribedDrawing(string faiDesignation)
    {
        var fileName = faiDesignation switch
        {
            "F3B" => "20-f3b",
            "F3F" => "70-f3f",
            "F3K" => "10-f3k",
            "F5J" => "30-f5j",
            "NZ E-RES" => "88-nz-r-eres2m",
            "NZ Premier Duration" => "79-nz-c-premier-duration",
            _ => throw new ArgumentException($"No corpus file mapped for {faiDesignation}.", nameof(faiDesignation)),
        };
        var definition = Corpus.All.Should().ContainSingle(c => c.FileName == fileName).Which.Definition;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));
    }

    [Given(@"^a prescribed-draw competition with (\d+) registered competitors$")]
    public async Task GivenAPrescribedDrawCompetitionWithRegisteredCompetitors(int count)
    {
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition(
                $"Prescribed Draw {slug}", "Taupo",
                new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), this.classContentHash!));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-prescribedraw-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }
    }

    // ----------------------------------------------------------------- When

    [When("^the contest director prescribes the preliminary phase setting these groups$")]
    public async Task WhenTheContestDirectorPrescribesThePreliminaryPhase(Table table) =>
        await PrescribeAsync(table);

    [When("^the contest director prescribes the corrected schedule$")]
    public async Task WhenTheContestDirectorPrescribesTheCorrectedSchedule(Table table) =>
        await PrescribeAsync(table);

    [When("^the contest director prescribes the preliminary phase naming these tasks and groups$")]
    public async Task WhenTheContestDirectorPrescribesNamingTasksAndGroups(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.namedTaskRefs = [.. table.Rows.Select(row => row["task"])];
        await PrescribeAsync(table);
    }

    [When("^the contest director tries to prescribe the preliminary phase setting these groups$")]
    public async Task WhenTheContestDirectorTriesToPrescribeThePreliminaryPhase(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, BuildRounds(table), CdName));
    }

    [When("^the contest director tries to prescribe the preliminary phase naming these tasks and groups$")]
    public async Task WhenTheContestDirectorTriesToPrescribeNamingTasksAndGroups(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.namedTaskRefs = [.. table.Rows.Select(row => row["task"])];
        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, BuildRounds(table), CdName));
    }

    // A multi-task (F3B) round is prescribed per task-round: rows are keyed by
    // task (A, B, C in flying order) and group, and the round names no task.
    [When("^the contest director tries to prescribe the F3B round with these task-round groups$")]
    public async Task WhenTheContestDirectorTriesToPrescribeTheF3BRound(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var taskRounds = table.Rows
            .GroupBy(row => row["task"])
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(taskRows => new PrescribedTaskRound([.. taskRows
                .OrderBy(row => int.Parse(row["group"], System.Globalization.CultureInfo.InvariantCulture))
                .Select(row => new PrescribedGroup(ParseFlyingOrder(row["flying order"])))]))
            .ToList();

        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, [new PrescribedRound(null, [], taskRounds)], CdName));
    }

    [When(@"^the contest director tries to draw (\d+) rounds of the preliminary phase$")]
    public async Task WhenTheContestDirectorTriesToDrawRounds(int rounds) =>
        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));

    // NZ.7.9(f)(i): at least 4 rounds for the contest to be official; fewer is advised, never refused.
    [Then(@"^the (prescription|draw) succeeds with one warning that (\d+) rounds are below the E-RES minimum of (\d+)$")]
    public async Task ThenTheRoundCountWarns(string verb, int rounds, int minimum)
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "fewer rounds than the minimum warns, it is never refused");
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.rawResponse.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.TryGetProperty("warnings", out var warningsElement).Should().BeTrue();
        var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(warningsElement.GetRawText(), ApiClient.Options)!;
        var warning = warnings.Should().ContainSingle().Subject;
        warning.Code.Should().Be(verb == "draw" ? "drawPhase.roundsBelowClassMinimum" : "prescribeDraw.roundsBelowClassMinimum");
        warning.Message.Should().Contain($"{rounds}");
        warning.Message.Should().Contain($"{minimum}");
    }

    [Then("^the drawn phase retains the rounds warning$")]
    public async Task ThenTheDrawnPhaseRetainsTheRoundsWarning()
    {
        var phase = await CompetitionPhaseAsync();
        phase.Warnings.Should().ContainSingle().Which.Code.Should().EndWith(".roundsBelowClassMinimum");
        phase.Rounds.Should().HaveCount(3);
    }

    [Then("^the F3B prescription succeeds with one below-minimum warning naming Speed group 1 of 4 pilots$")]
    public async Task ThenTheF3BPrescriptionSucceedsWithOneBelowMinimumWarning()
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "an undersized F3B group warns, it is never refused");
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.rawResponse.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.TryGetProperty("warnings", out var warningsElement).Should().BeTrue(
            "a SHOULD breach returns the {{value, warnings}} envelope");
        var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(warningsElement.GetRawText(), ApiClient.Options)!;
        var below = warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").ToList();
        var warning = below.Should().ContainSingle().Subject;
        warning.Message.Should().StartWith("Round 1, task-round 3 ('C'), group 1:");
        warning.Message.Should().Contain("4 member(s)");
        warning.Message.Should().Contain("(8)");
    }

    [Then("^the drawn phase retains that Speed warning$")]
    public async Task ThenTheDrawnPhaseRetainsThatSpeedWarning()
    {
        var phase = await CompetitionPhaseAsync();
        var below = phase.Warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").ToList();
        var warning = below.Should().ContainSingle().Subject;
        warning.Message.Should().StartWith("Round 1, task-round 3 ('C'), group 1:");
    }

    [Then("^the F3B prescription is refused because a group has a single pilot$")]
    [Then("^the prescription is refused because a group has a single pilot$")]
    public async Task ThenThePrescriptionIsRefusedBecauseAGroupHasASinglePilot()
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadProblemTitleAsync(this.rawResponse)).Should().Be("prescribeDraw.groupTooSmall");
    }

    [When(@"^the contest director rejects the prescribed draw because ""(.+)""$")]
    public async Task WhenTheContestDirectorRejectsThePrescribedDrawBecause(string reason)
    {
        this.rawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/reject-draw", new RejectDraw(this.competitionId, reason));
        this.rawResponse.EnsureSuccessStatusCode();
    }

    [When("^the contest director accepts the prescribed draw$")]
    public async Task WhenTheContestDirectorAcceptsThePrescribedDraw() =>
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));

    // Members are stored in the flying order sent, so the read shows that sequence unsorted;
    // ordinals are assigned by position.
    [Then("^the competition reads these groups in these flying orders$")]
    public async Task ThenTheCompetitionReadsTheseGroupsInTheseFlyingOrders(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var expected = table.Rows
            .Select(row => (Ordinal: int.Parse(row["group"], System.Globalization.CultureInfo.InvariantCulture), Members: FlyingOrderOrdinals(row["flying order"])))
            .OrderBy(g => g.Ordinal)
            .ToList();

        var phase = await CompetitionPhaseAsync();
        var groups = phase.Rounds.Single().TaskRounds.Single().Groups
            .OrderBy(g => g.Ordinal).ToList();

        groups.Select(g => g.Ordinal).Should().Equal(expected.Select(g => g.Ordinal));

        foreach (var i in Enumerable.Range(0, expected.Count))
        {
            groups[i].CompetitorRefs
                .Select(c => this.competitors.IndexOf(c) + 1)
                .Should().Equal(expected[i].Members);
        }
    }

    [Then(@"^the prescription is refused because pilot (\d+) is left unplaced$")]
    public async Task ThenThePrescriptionIsRefusedBecausePilotIsLeftUnplaced(int unplacedOrdinal)
    {
        // The competitorMissing message does not name the pilot, so only the failure code is
        // asserted; the ordinal stays in the step text for readers.
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadProblemTitleAsync(this.rawResponse)).Should().Be("prescribeDraw.competitorMissing");
    }

    // A 5-group under F5J's should-level minimum 6 prescribes (200), with a warning
    // naming the group and both sizes.
    [Then(@"^the prescription succeeds with a warning naming group (\d+)$")]
    public async Task ThenThePrescriptionSucceedsWithAWarningNamingGroup(int groupOrdinal)
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.rawResponse.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.TryGetProperty("warnings", out _).Should().BeTrue(
            "a SHOULD breach returns the {{value, warnings}} envelope, not the bare value");
        var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(
            document.RootElement.GetProperty("warnings").GetRawText(), ApiClient.Options)!;
        var warning = warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Should().ContainSingle().Subject;
        warning.Message.Should().Contain($"group {groupOrdinal}");
        warning.Message.Should().Contain("5 member(s)");
        warning.Message.Should().Contain("(6)");

        // The API path does not omit nulls as the event path does, so a response warning
        // carries "subjects": null.
        var rawWarning = document.RootElement.GetProperty("warnings").EnumerateArray()
            .Single(w => w.GetProperty("code").GetString() == "prescribeDraw.groupBelowClassMinimum");
        rawWarning.TryGetProperty("subjects", out var subjects).Should().BeTrue(
            "the advisory carries the optional subject list on the API path");
        subjects.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
    }

    // NZ.7.9(f)(iii): a minimum of 4 pilots a group "where possible".
    // F3K.9.1: a group must consist of at least 5 competitors; NZ clubs run smaller, so it warns.
    [Then(@"^the prescription warns that group (\d+) of (\d+) pilots is below the (?:E-RES|F3K) minimum of (\d+)$")]
    public async Task ThenThePrescriptionWarnsThatAGroupIsBelowTheMinimum(int groupOrdinal, int size, int minimum)
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "a short group warns, it is never refused");
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.rawResponse.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.TryGetProperty("warnings", out var warningsElement).Should().BeTrue();
        var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(warningsElement.GetRawText(), ApiClient.Options)!;
        var warning = warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Should().ContainSingle().Subject;
        warning.Message.Should().Contain($"group {groupOrdinal}:");
        warning.Message.Should().Contain($"{size} member(s)");
        warning.Message.Should().Contain($"({minimum})");
    }

    [Then(@"^the drawn phase retains the (?:E-RES|F3K) warning naming group (\d+)$")]
    public async Task ThenTheDrawnPhaseRetainsTheShortGroupWarning(int groupOrdinal)
    {
        var phase = await CompetitionPhaseAsync();
        var warning = phase.Warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Should().ContainSingle().Subject;
        warning.Message.Should().Contain($"group {groupOrdinal}:");
    }

    // The same warning is retained on the folded phase, visible via GET /competition.
    [Then(@"^the drawn phase retains the warning naming group (\d+)$")]
    public async Task ThenTheDrawnPhaseRetainsTheWarningNamingGroup(int groupOrdinal)
    {
        var phase = await CompetitionPhaseAsync();
        var warning = phase.Warnings.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Should().ContainSingle().Subject;
        warning.Message.Should().Contain($"group {groupOrdinal}");
        warning.Message.Should().Contain("5 member(s)");
    }

    // A must-level minimum (F3F, 10) still refuses with the stable code, leaving the phase undrawn.
    [Then("^the prescription is refused as below the class minimum$")]
    public async Task ThenThePrescriptionIsRefusedAsBelowTheClassMinimum()
    {
        this.rawResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadProblemTitleAsync(this.rawResponse)).Should().Be("prescribeDraw.groupBelowClassMinimum");
    }

    [Then("^the competition reads as having nothing drawn$")]
    public async Task ThenTheCompetitionReadsAsHavingNothingDrawn()
    {
        // The refusal appended nothing: no PhaseDrawn means no live phase at
        // all (D2 removal semantics keep Phases holding live phases only).
        var view = await CompetitionViewAsync();
        view.Competition.Phases.Should().BeEmpty();
    }

    [Then("^each prescribed round carries its named task with the field placed exactly once$")]
    public async Task ThenEachPrescribedRoundCarriesItsNamedTask()
    {
        var phase = await CompetitionPhaseAsync();
        var rounds = phase.Rounds.OrderBy(r => r.Ordinal).ToList();

        rounds.Select(r => r.TaskRounds.Single().TaskRef).Should().Equal(this.namedTaskRefs);

        foreach (var round in rounds)
        {
            var placed = round.TaskRounds.Single().Groups.Single().CompetitorRefs;
            placed.Should().BeEquivalentTo(this.competitors);
            placed.Distinct().Count().Should().Be(this.competitors.Count);
        }
    }

    [Then("^the competition reads as having its prescribed draw accepted$")]
    public async Task ThenTheCompetitionReadsAsHavingItsPrescribedDrawAccepted()
    {
        // Folded state: the live phase's Draw.Status.
        var view = await CompetitionViewAsync();
        view.Competition.Phases.Single().Draw.Status.Should().Be("accepted");

        // Read model: the summary's State moved with acceptance, exactly as it
        // does on the generated path (AcceptingTheDrawSteps' D8 check).
        var summaries = await ApiClient.GetAsync<IReadOnlyList<CompetitionSummary>>(
            Client, new Uri($"/competitions?classContentHash={this.classContentHash}", UriKind.RelativeOrAbsolute));
        summaries.Single(s => s.Id == this.competitionId).State.Should().Be("accepted");
    }

    // ------------------------------------------------------------ Helpers

    private async Task PrescribeAsync(Table table) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/prescribe-draw", new PrescribeDraw(this.competitionId, BuildRounds(table), CdName));

    // One row per group; round, task and group columns are optional, and ordinals are
    // assigned by position.
    private List<PrescribedRound> BuildRounds(Table table)
    {
        var hasRound = table.Header.Any(header => header == "round");
        var hasTask = table.Header.Any(header => header == "task");
        var hasGroup = table.Header.Any(header => header == "group");

        return [.. table.Rows
            .Select((row, index) => (
                Round: hasRound ? int.Parse(row["round"], System.Globalization.CultureInfo.InvariantCulture) : 1,
                TaskRef: hasTask ? row["task"] : null,
                Group: hasGroup ? int.Parse(row["group"], System.Globalization.CultureInfo.InvariantCulture) : index + 1,
                Members: ParseFlyingOrder(row["flying order"])))
            .GroupBy(r => r.Round)
            .OrderBy(g => g.Key)
            .Select(roundRows => new PrescribedRound(
                TaskRef: roundRows.First().TaskRef,
                Groups: [.. roundRows.OrderBy(r => r.Group).Select(r => new PrescribedGroup(r.Members))]))];
    }

    private List<CompetitorId> ParseFlyingOrder(string csv) =>
        [.. FlyingOrderOrdinals(csv).Select(ordinal => this.competitors[ordinal - 1])];

    // Pilots appear by registration ordinal, and the comma list is the flying order sent.
    private static IEnumerable<int> FlyingOrderOrdinals(string csv) =>
        csv.Split(',').Select(s => int.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture));

    private async Task<Phase> CompetitionPhaseAsync()
    {
        var view = await CompetitionViewAsync();
        return view.Competition.Phases.Single();
    }

    private async Task<CompetitionView> CompetitionViewAsync() =>
        await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private static async Task<string> ReadProblemTitleAsync(HttpResponseMessage response)
    {
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        return document.RootElement.GetProperty("title").GetString()!;
    }
}

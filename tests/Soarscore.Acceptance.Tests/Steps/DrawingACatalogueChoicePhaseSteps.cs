// Step text is distinct from other bindings: a regex shared across two Binding classes is ambiguous.

using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class DrawingACatalogueChoicePhaseSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private CompetitionId competitionId;
    private List<string> namedTaskRefs = [];
    private HttpResponseMessage? drawResponse;
    private IReadOnlyList<Advisory> sizeWarnings = [];

    [Given(@"^the F3K class is published and adopted by a competition with (\d+) registered competitors$")]
    public Task GivenTheF3KClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count) =>
        PublishAndAdoptAsync(Corpus.All.Single(c => c.FileName == "10-f3k").Definition, count);

    [Given(@"^the NZ F3K GliderScore class is published and adopted by a competition with (\d+) registered competitors$")]
    public Task GivenTheNzF3KGliderScoreClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count) =>
        PublishAndAdoptAsync(SeedNzF3KGliderscore.Definition, count);

    [Given(@"^the NZ F3K NDC class is published and adopted by a competition with (\d+) registered competitors$")]
    public Task GivenTheNzF3KNdcClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count) =>
        PublishAndAdoptAsync(SeedNzF3KNdc.Definition, count);

    private async Task PublishAndAdoptAsync(ClassDefinition definition, int count)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Catalogue Draw {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-catalogue-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [When("^the CD draws the preliminary phase naming these tasks$")]
    public async Task WhenTheCdDrawsThePreliminaryPhaseNamingTheseTasks(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.namedTaskRefs = [.. table.Rows.Select(row => row["task"])];
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, this.namedTaskRefs.Count, this.namedTaskRefs));
    }

    [When("^the CD attempts to draw the preliminary phase naming these tasks$")]
    public Task WhenTheCdAttemptsToDrawThePreliminaryPhaseNamingTheseTasks(Table table) =>
        AttemptToDrawAsync(table, targetGroupSize: null);

    [When(@"^the CD attempts to draw the preliminary phase in groups of (\d+) naming these tasks$")]
    public Task WhenTheCdAttemptsToDrawThePreliminaryPhaseInGroupsNamingTheseTasks(int groupSize, Table table) =>
        AttemptToDrawAsync(table, groupSize);

    private async Task AttemptToDrawAsync(Table table, int? targetGroupSize)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.namedTaskRefs = [.. table.Rows.Select(row => row["task"])];
        this.drawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/draw-phase", new DrawPhase(this.competitionId, this.namedTaskRefs.Count, this.namedTaskRefs, targetGroupSize));
    }

    [Then("^every round is drawn in groups of ([0-9, ]+) pilots$")]
    public async Task ThenEveryRoundIsDrawnInGroupsOf(string sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        this.drawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "a short group or field warns, it is never refused");
        var expected = sizes.Split(',').Select(size => int.Parse(size, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

        var rounds = (await CompetitionPhaseAsync()).Rounds;
        rounds.Should().HaveCount(this.namedTaskRefs.Count);
        rounds.Should().AllSatisfy(round =>
            round.TaskRounds.Single().Groups.Select(g => g.CompetitorRefs.Length).Should().Equal(expected));
    }

    [Then(@"^the draw warns once a round that (groups|a field) of (\d+) (?:are|is) below the class minimum of (\d+)$")]
    public async Task ThenTheDrawWarnsOnceARound(string shortOf, int size, int minimum)
    {
        var code = shortOf == "groups" ? "drawPhase.groupBelowClassMinimum" : "drawPhase.fieldTooSmall";
        using var document = System.Text.Json.JsonDocument.Parse(
            await this.drawResponse!.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        document.RootElement.TryGetProperty("warnings", out var warningsElement).Should().BeTrue();
        this.sizeWarnings = [.. System.Text.Json.JsonSerializer
            .Deserialize<IReadOnlyList<Advisory>>(warningsElement.GetRawText(), ApiClient.Options)!
            .Where(w => w.Code == code)];

        this.sizeWarnings.Select(w => w.Message.Split(':')[0]).Should().Equal(
            this.namedTaskRefs.Select((task, index) => $"Round {index + 1} ('{task}')"));
        this.sizeWarnings.Should().OnlyContain(w => w.Message.Contains($"({size})") && w.Message.Contains($"({minimum})"));
    }

    [Then("^the competition still shows those warnings$")]
    public async Task ThenTheCompetitionStillShowsThoseWarnings()
    {
        var phase = await CompetitionPhaseAsync();
        phase.Warnings.Where(w => w.Code == this.sizeWarnings[0].Code).Should().BeEquivalentTo(this.sizeWarnings);
    }

    private async Task<Phase> CompetitionPhaseAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return view.Competition.Phases.Single();
    }

    [Then("^each round is scheduled with its named task$")]
    public async Task ThenEachRoundIsScheduledWithItsNamedTask()
    {
        var phase = await CompetitionPhaseAsync();
        var rounds = phase.Rounds.OrderBy(r => r.Ordinal).ToList();

        rounds.Should().HaveCount(this.namedTaskRefs.Count);
        rounds.Select(r => r.TaskRounds.Single().TaskRef).Should().BeEquivalentTo(this.namedTaskRefs, o => o.WithStrictOrdering());
    }

    // The refusal states the catalogue size, not the repeated code, so only the stable
    // failure code and the rule are asserted.
    [Then("^the draw is refused because the tasks are not distinct$")]
    public async Task ThenTheDrawIsRefusedBecauseTheTasksAreNotDistinct()
    {
        this.drawResponse.Should().NotBeNull();
        this.drawResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.drawResponse.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be("drawPhase.taskSelectionNotDistinct");
        problem.Detail.Should().Contain("different task every round");
    }

    [Then("^the draw is refused because the task is not in the class's catalogue$")]
    public async Task ThenTheDrawIsRefusedBecauseTheTaskIsNotInTheClassCatalogue()
    {
        this.drawResponse.Should().NotBeNull();
        this.drawResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await this.drawResponse.Content.ReadFromJsonAsync<ProblemDetails>(ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be("drawPhase.taskNotInCatalogue");
    }
}

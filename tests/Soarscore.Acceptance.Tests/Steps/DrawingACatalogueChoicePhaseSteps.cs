// kanban/completed/catalogue-choice-draws-plan.md WI-7 part 2 — step
// definitions for Features/DrawingACatalogueChoicePhase.feature. Same real-HTTP
// discipline as CapturingAScoreSteps.cs/ScoringACompetitionSteps.cs: a
// self-contained [Binding] class with its own Given/When/Then phrasing (a
// step regex shared verbatim across two Binding classes is ambiguous to
// Reqnroll, per the existing precedent's own note), so this class does not
// attempt to reuse CapturingAScoreSteps' "a published ... class definition"
// step text even though the two do the same thing underneath.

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

    [Given(@"^the F3K class is published and adopted by a competition with (\d+) registered competitors$")]
    public Task GivenTheF3KClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count) =>
        PublishAndAdoptAsync(Corpus.All.Single(c => c.FileName == "10-f3k").Definition, count);

    [Given(@"^the NZ F3K GliderScore class is published and adopted by a competition with (\d+) registered competitors$")]
    public Task GivenTheNzF3KGliderScoreClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count) =>
        PublishAndAdoptAsync(SeedNzF3KGliderscore.Definition, count);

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
    public async Task WhenTheCdAttemptsToDrawThePreliminaryPhaseNamingTheseTasks(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        this.namedTaskRefs = [.. table.Rows.Select(row => row["task"])];
        this.drawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/draw-phase", new DrawPhase(this.competitionId, this.namedTaskRefs.Count, this.namedTaskRefs));
    }

    [Then("^each round is scheduled with its named task$")]
    public async Task ThenEachRoundIsScheduledWithItsNamedTask()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var rounds = view.Competition.Phases.Single().Rounds.OrderBy(r => r.Ordinal).ToList();

        rounds.Should().HaveCount(this.namedTaskRefs.Count);
        rounds.Select(r => r.TaskRounds.Single().TaskRef).Should().BeEquivalentTo(this.namedTaskRefs, o => o.WithStrictOrdering());
    }

    // The domain's taskSelectionNotDistinct message states the catalogue
    // size, not the specific repeated code (Competition.cs's DrawPhase —
    // "one code, and a message that states the catalogue size, is enough" per
    // the plan's own WI-2 note) — so this asserts the stable failure code and
    // that the message names the actual rule broken, not a literal echo of
    // which task repeated.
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

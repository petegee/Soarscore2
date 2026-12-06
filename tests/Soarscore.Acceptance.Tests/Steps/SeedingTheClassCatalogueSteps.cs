// kanban/completed/seed-class-corpus-at-startup.md WI-5 — the acceptance
// proof of startup seeding. The host under test is the run's one
// WebApplicationFactory, which AcceptanceFixture pointed at the repo's frozen
// corpus before it built (the same thing the Docker image does with /app/seed);
// by the time any scenario runs, the seeder has already published through the
// ordinary PublishClassDefinition door. So the Given here re-states the
// startup wiring, the When reads the catalogue over real HTTP, and the Then
// checks identity the only honest way: recomputing each corpus file's content
// hash and finding it in the projected class_library.

using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class SeedingTheClassCatalogueSteps
{
    private string corpusDirectory = null!;
    private IReadOnlyList<ClassDefinitionSummary>? catalogue;
    private ClassDefinition? clubClass;
    private string? clubClassJson;

    [Given("^the class corpus the application ships$")]
    public void GivenTheClassCorpusTheApplicationShips()
    {
        this.corpusDirectory = SeedCorpusLocation.FindJsonDirectory();
        Directory.Exists(this.corpusDirectory).Should().BeTrue(
            $"{this.corpusDirectory} is what AcceptanceFixture pointed the seeder at; without it the host started with an empty catalogue and this scenario is measuring nothing");
    }

    [Given("^a club class whose time metric is called \"(\\w+)\" and declares a duration$")]
    public void GivenAClubClassWhoseTimeMetricIsCalled(string metricName)
    {
        this.clubClass = ClubClass.Build(metricName, declaresDuration: true);
    }

    [When("^the club class is published and read back by its content hash$")]
    public async Task WhenTheClubClassIsPublishedAndReadBack()
    {
        var hash = await ApiClient.PostCommandAsync<string>(
            AcceptanceFixture.Client, "/publish-class-definition", new PublishClassDefinition(this.clubClass!));
        var uri = new Uri($"/class-definition?contentHash={hash}", UriKind.RelativeOrAbsolute);
        this.clubClassJson = await AcceptanceFixture.Client.GetStringAsync(uri, TestContext.Current.CancellationToken);
    }

    [Then("^the metric \"(\\w+)\" is declared as the duration$")]
    public void ThenTheMetricIsDeclaredAsTheDuration(string metricName)
    {
        DurationOf(metricName).Should().BeTrue($"{metricName} is the class's declared duration");
    }

    [Then("^the metric \"(\\w+)\" is not declared as the duration$")]
    public void ThenTheMetricIsNotDeclaredAsTheDuration(string metricName)
    {
        DurationOf(metricName).Should().NotBe(true);
    }

    [Then("^the metric \"(\\w+)\" carries no duration on the wire$")]
    public void ThenTheMetricCarriesNoDurationOnTheWire(string metricName)
    {
        using var document = JsonDocument.Parse(this.clubClassJson!);
        var metric = document.RootElement.GetProperty("phases")[0].GetProperty("tasks")[0]
            .GetProperty("metrics").EnumerateArray()
            .Single(m => m.GetProperty("name").GetString() == metricName);

        metric.TryGetProperty("duration", out var duration).Should().BeFalse(
            $"a metric that declares no duration is read without the field, not with {duration}");
    }

    [Then("^every corpus metric called flightTime, glideTime or courseTime is declared as its task's duration and no other corpus metric is$")]
    public async Task ThenEveryElapsedTimeMetricIsDeclaredAsTheDuration()
    {
        this.catalogue.Should().NotBeNull("the When step must have queried the catalogue first");
        string[] elapsedTimeNames = ["flightTime", "glideTime", "courseTime"];

        foreach (var file in Directory.GetFiles(this.corpusDirectory, "*.json"))
        {
            var json = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            var hash = ClassDefinitionHashing.ComputeContentHash(
                JsonSerializer.Deserialize<ClassDefinition>(json, ApiClient.Options)!);
            var served = await ApiClient.GetAsync<ClassDefinition>(
                AcceptanceFixture.Client, new Uri($"/class-definition?contentHash={hash}", UriKind.RelativeOrAbsolute));

            foreach (var metric in served.Phases.SelectMany(p => p.Tasks).SelectMany(t => t.Metrics))
            {
                (metric.Duration == true).Should().Be(
                    elapsedTimeNames.Contains(metric.Name, StringComparer.Ordinal),
                    $"{Path.GetFileName(file)} metric {metric.Name}");
            }
        }
    }

    [When("^the class catalogue is queried$")]
    public async Task WhenTheClassCatalogueIsQueried()
    {
        this.catalogue = await ApiClient.GetAsync<IReadOnlyList<ClassDefinitionSummary>>(
            AcceptanceFixture.Client, new Uri("/class-definitions", UriKind.RelativeOrAbsolute));
    }

    private bool? DurationOf(string metricName) =>
        JsonSerializer.Deserialize<ClassDefinition>(this.clubClassJson!, ApiClient.Options)!
            .Phases.SelectMany(p => p.Tasks).SelectMany(t => t.Metrics)
            .Single(m => m.Name == metricName).Duration;

    [Then("^every seed class is listed under its content hash$")]
    public async Task ThenEverySeedClassIsListedUnderItsContentHash()
    {
        this.catalogue.Should().NotBeNull("the When step must have queried the catalogue first");

        var files = Directory.GetFiles(this.corpusDirectory, "*.json");
        // Twins Corpus.ExpectedCount; the seed tool pins the canonical literal.
        files.Should().HaveCount(23, "the corpus count is pinned by the seed tool; the catalogue must carry all of it");

        foreach (var file in files)
        {
            var json = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            var definition = JsonSerializer.Deserialize<ClassDefinition>(json, ApiClient.Options)!;
            var hash = ClassDefinitionHashing.ComputeContentHash(definition);

            this.catalogue.Should().Contain(summary => summary.ContentHash == hash,
                $"{Path.GetFileName(file)} must be in the catalogue after startup seeding");
        }
    }

    [Then("^the NZ F3K GliderScore class is listed under its content hash$")]
    public void ThenTheNzF3KGliderScoreClassIsListedUnderItsContentHash()
    {
        this.catalogue.Should().NotBeNull("the When step must have queried the catalogue first");

        var definition = SeedNzF3KGliderscore.Definition;
        var hash = ClassDefinitionHashing.ComputeContentHash(definition);

        this.catalogue.Should().ContainSingle(summary => summary.ContentHash == hash)
            .Which.Name.Should().Be(definition.Name);
    }
}

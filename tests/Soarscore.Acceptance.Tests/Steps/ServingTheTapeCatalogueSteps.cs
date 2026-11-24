// ss_tape-catalogue-on-the-wire.md WI-5 — the acceptance proof of startup tape
// loading. The host under test is the run's one WebApplicationFactory, which
// AcceptanceFixture pointed at the repo's frozen corpus before it built (the
// same thing the Docker image does with /app/seed, tapes included); by the
// time any scenario runs, TapeCatalogueHost has already loaded the five tapes.
// So the Given re-states the startup wiring, the Whens read the catalogue
// over real HTTP, and the Thens check transcription the only honest way:
// field-for-field against the shipped JSON, plus the OpenAPI proof that no
// hand-written schema stands between the views and the wire (WI-4).
//
// Backend-independent by construction: no store interaction exists anywhere
// in this path, so this scenario runs on sqlite only and claims no
// both-backends proof.

using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Tapes;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ServingTheTapeCatalogueSteps
{
    private string tapesDirectory = null!;
    private IReadOnlyList<TapeView>? catalogue;
    private TapeView? tape;

    [Given("^the tape catalogue the application ships$")]
    public async Task GivenTheTapeCatalogueTheApplicationShips()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        this.tapesDirectory = Path.Combine(FindSeedJsonDirectory(), "tapes");
        Directory.Exists(this.tapesDirectory).Should().BeTrue(
            $"{this.tapesDirectory} is what the host loads at startup; without it this scenario is measuring nothing");
    }

    [When("^the tape catalogue is queried$")]
    public async Task WhenTheTapeCatalogueIsQueried()
    {
        this.catalogue = await ApiClient.GetAsync<IReadOnlyList<TapeView>>(
            AcceptanceFixture.Client, new Uri("/tapes", UriKind.RelativeOrAbsolute));
    }

    [Then("^the five pinned tape stems are listed$")]
    public void ThenTheFivePinnedTapeStemsAreListed()
    {
        this.catalogue.Should().NotBeNull("the When step must have queried the catalogue first");
        this.catalogue.Should().HaveCount(TapeView.ExpectedTapeCount,
            "the served count is pinned by the ported ExpectedTapeCount");
        this.catalogue!.Select(t => t.Key).Should().BeEquivalentTo(
            "tape-nz-f3j-side", "tape-nz-f3j-hybrid", "tape-nz-f3b-side", "tape-nz-ales-m-10m", "tape-measure");
    }

    [Then("^the openapi document describes the tape routes$")]
    public static async Task ThenTheOpenApiDocumentDescribesTheTapeRoutes()
    {
        var response = await AcceptanceFixture.Client.GetAsync(new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");
        var document = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        document.Should().Contain("\"/tapes\"",
            "GET /tapes is generated from the FindTapes view — no hand-written schema");
        document.Should().Contain("\"/tape\"",
            "GET /tape is generated from the GetTape view — no hand-written schema");
    }

    [When("^the F3J side tape is fetched$")]
    public async Task WhenTheF3JSideTapeIsFetched()
    {
        this.tape = await ApiClient.GetAsync<TapeView>(
            AcceptanceFixture.Client, new Uri("/tape?key=tape-nz-f3j-side", UriKind.RelativeOrAbsolute));
    }

    [Then("^it transcribes to its reading scale field-for-field$")]
    public async Task ThenItTranscribesToItsReadingScaleFieldForField()
    {
        this.tape.Should().NotBeNull("the When step must have fetched the tape first");
        this.tape!.Key.Should().Be("tape-nz-f3j-side");
        this.tape.DisplayName.Should().Be("NZ F3J side",
            "the display name rides the view for the picker — and goes no further");

        var json = await File.ReadAllTextAsync(
            Path.Combine(this.tapesDirectory, "tape-nz-f3j-side.json"), TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var scale = this.tape.ToReadingScale();
        scale.Unit.Should().Be("m");
        scale.OffScaleReading.Should().Be(0m,
            "offTapeReading transcribes verbatim");

        var marks = root.GetProperty("marks").EnumerateArray().ToArray();
        scale.Marks.Should().HaveCount(marks.Length);
        for (var i = 0; i < marks.Length; i++)
        {
            scale.Marks[i].UpTo.Should().Be(marks[i].GetProperty("upTo").GetDecimal());
            scale.Marks[i].Reading.Should().Be(marks[i].GetProperty("reading").GetDecimal());
        }

        scale.Marks[0].Should().Be(new Domain.PublishedClassDefinition.ScaleMark(0.2m, 100m),
            "spot check: the first F3J-side mark reads 100 at 0.2 m");
        scale.Marks[^1].Should().Be(new Domain.PublishedClassDefinition.ScaleMark(15m, 30m),
            "spot check: the last F3J-side mark reads 30 at 15 m");
    }

    private static string FindSeedJsonDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        // .git is a *file* (gitdir pointer) in a linked worktree — accept either
        // shape or every worktree-hosted test run fails to find the seed corpus.
        while (directory is not null && !(Directory.Exists(Path.Combine(directory.FullName, ".git")) || File.Exists(Path.Combine(directory.FullName, ".git"))))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("Could not find the repository root from the test's base directory.")
            : Path.Combine(directory.FullName, "tools", "Soarscore.SeedData", "json");
    }
}

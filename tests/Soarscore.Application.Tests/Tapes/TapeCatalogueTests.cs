// ss_tape-catalogue-on-the-wire.md WI-5. The catalogue's own tests: it loads
// the shipped tapes, fails fast naming defective files, refuses null
// UpTo, answers unknown keys with not-found (no guess, no fallback), and
// transcribes every tape field-for-field against the shipped JSON — including
// the ALES M null off-scale reading and the dropped display name.
//
// The drift guard pins the WI-0 ported ExpectedTapeCount against the served
// count (never the tools TapeCorpus.ExpectedCount) and asserts the class
// corpus shows no delta.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Queries.Tapes;
using Soarscore.Application.Tapes;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Tapes;

public sealed class TapeCatalogueTests
{
    private static readonly string[] PinnedStems =
    [
        "tape-nz-f3j-side",
        "tape-nz-f3j-hybrid",
        "tape-nz-f3b-side",
        "tape-nz-ales-m-10m",
        "tape-measure",
    ];

    // ------------------------------------------------------------ the corpus

    [Fact]
    public async Task Loads_the_five_shipped_tapes_keyed_by_file_stem()
    {
        var tapes = await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken);

        tapes.Select(t => t.Key).Should().BeEquivalentTo(PinnedStems,
            "the stems are the stable route keys the picker fetches detail panes by");
        tapes.Should().HaveCount(TapeView.ExpectedTapeCount,
            "the served count is pinned by the ported ExpectedTapeCount");
    }

    [Fact]
    public async Task Reloading_from_disk_is_a_safe_no_op()
    {
        var directory = FindTapesDirectory();
        var first = await TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);
        var second = await TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);

        second.Select(t => t.Key).Should().BeEquivalentTo(first.Select(t => t.Key),
            "re-boot reloads from disk — no store exists to append to, so there is nothing to double-count");
        second.Should().HaveCount(TapeView.ExpectedTapeCount);
    }

    [Fact]
    public void Served_count_matches_the_ported_pin_and_the_class_corpus_shows_no_delta()
    {
        TapeView.ExpectedTapeCount.Should().Be(5,
            "the pin moves only by an explicit catalogue change in the same commit");

        var classFiles = Directory.GetFiles(FindSeedJsonDirectory(), "*.json");
        classFiles.Should().HaveCount(19,
            "the tapes ship beside the classes, counted separately — the class corpus shows no delta from this story");
    }

    // -------------------------------------------------------- failure paths

    [Fact]
    public async Task An_integrity_defect_fails_fast_naming_the_file()
    {
        var directory = TemporaryTapes(("broken-tape.json", """
            {"name":"Broken","unit":"m","marks":[{"upTo":2,"reading":10},{"upTo":1,"reading":9}],"offTapeReading":0}
            """));

        var load = () => TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*broken-tape.json*ascend*");
    }

    [Fact]
    public async Task A_repeated_reading_fails_fast_naming_the_file()
    {
        var directory = TemporaryTapes(("echo-tape.json", """
            {"name":"Echo","unit":"m","marks":[{"upTo":1,"reading":5},{"upTo":2,"reading":5}]}
            """));

        var load = () => TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*echo-tape.json*distinct*");
    }

    [Fact]
    public async Task Malformed_json_names_the_file()
    {
        var directory = TemporaryTapes(("garbage.json", "{ not json"));

        var load = () => TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*garbage.json*");
    }

    [Fact]
    public async Task A_null_up_to_is_refused_naming_the_file()
    {
        var directory = TemporaryTapes(("open-tape.json", """
            {"name":"Open","unit":"m","marks":[{"upTo":1,"reading":7},{"reading":6}],"offTapeReading":0}
            """));

        var load = () => TapeCatalogueLoader.LoadAsync(directory, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*open-tape.json*unbounded*");
    }

    [Fact]
    public async Task A_missing_directory_is_a_wiring_error()
    {
        var missing = Path.Combine(Path.GetTempPath(), "soarscore-no-such-tapes-" + Guid.NewGuid().ToString("N"));

        var load = () => TapeCatalogueLoader.LoadAsync(missing, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<DirectoryNotFoundException>())
            .WithMessage("*" + missing + "*");
    }

    [Fact]
    public async Task An_unknown_key_is_not_found_with_no_guess_no_fallback()
    {
        var catalogue = new TapeCatalogue();
        catalogue.ReplaceAll(await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken));
        var handler = new GetTapeHandler(catalogue);

        var result = await handler.HandleAsync(
            new GetTape("tape-no-such-side"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue("an unknown key is a refusal, never a guess");
        result.Code.Should().Be("tape.notFound");
    }

    [Fact]
    public async Task A_known_key_resolves_through_the_handler()
    {
        var catalogue = new TapeCatalogue();
        catalogue.ReplaceAll(await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken));
        var handler = new GetTapeHandler(catalogue);

        var result = await handler.HandleAsync(
            new GetTape("tape-nz-f3j-side"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeFalse();
        result.Value.Key.Should().Be("tape-nz-f3j-side");
    }

    [Fact]
    public async Task Find_resolves_the_whole_catalogue()
    {
        var catalogue = new TapeCatalogue();
        catalogue.ReplaceAll(await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken));
        var handler = new FindTapesHandler(catalogue);

        var result = await handler.HandleAsync(
            new FindTapes(), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeFalse();
        result.Value.Select(t => t.Key).Should().BeEquivalentTo(PinnedStems);
    }

    // ------------------------------------------------------- transcription

    [Theory]
    [InlineData("tape-nz-f3j-side")]
    [InlineData("tape-nz-f3j-hybrid")]
    [InlineData("tape-nz-f3b-side")]
    [InlineData("tape-nz-ales-m-10m")]
    [InlineData("tape-measure")]
    public async Task Every_tape_transcribes_field_for_field_against_its_shipped_json(string stem)
    {
        var tapes = await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken);
        var view = tapes.Single(t => t.Key == stem);

        var json = await File.ReadAllTextAsync(
            Path.Combine(FindTapesDirectory(), stem + ".json"), TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        view.DisplayName.Should().Be(root.GetProperty("name").GetString(),
            "the display name rides the view for the picker");
        var scale = view.ToReadingScale();
        scale.Unit.Should().Be(root.GetProperty("unit").GetString(),
            "unit is transcribed verbatim so the consumer matches tape to metric");

        var marks = root.GetProperty("marks").EnumerateArray().ToArray();
        scale.Marks.Should().HaveCount(marks.Length);
        for (var i = 0; i < marks.Length; i++)
        {
            scale.Marks[i].UpTo.Should().Be(marks[i].GetProperty("upTo").GetDecimal(),
                $"mark {i} UpTo transcribes verbatim as a decimal");
            scale.Marks[i].Reading.Should().Be(marks[i].GetProperty("reading").GetDecimal(),
                $"mark {i} Reading transcribes verbatim as a decimal");
        }

        if (root.TryGetProperty("offTapeReading", out var offTape))
        {
            scale.OffScaleReading.Should().Be(offTape.GetDecimal(),
                "offTapeReading transcribes verbatim including its value");
        }
        else
        {
            scale.OffScaleReading.Should().BeNull(
                "the ALES M tape omits it — terminal band with no reading, never a fabricated one");
        }
    }

    [Fact]
    public async Task The_display_name_never_enters_the_scale()
    {
        var tapes = await TapeCatalogueLoader.LoadAsync(
            FindTapesDirectory(), TestContext.Current.CancellationToken);

        foreach (var view in tapes)
        {
            var scale = view.ToReadingScale();
            // ImmutableArray<T>.Equals is reference-based, so record equality
            // can never hold across two transcriptions — compare structurally.
            scale.Unit.Should().Be(view.Unit);
            scale.OffScaleReading.Should().Be(view.OffTapeReading);
            scale.Marks.Select(m => (m.UpTo, m.Reading)).Should().BeEquivalentTo(
                view.Marks.Select(m => (m.UpTo, m.Reading)),
                $"every mark of {view.Key} transcribes and nothing else does — "
                + $"the display name ({view.DisplayName}) is dropped at transcription");
            typeof(ReadingScale).GetProperty("Name").Should().BeNull(
                "the scale structurally has nowhere for a name to go");
        }
    }

    // -------------------------------------------------------------- plumbing

    private static string TemporaryTapes(params (string FileName, string Content)[] files)
    {
        var directory = Path.Combine(Path.GetTempPath(), "soarscore-tapes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        foreach (var (fileName, content) in files)
        {
            File.WriteAllText(Path.Combine(directory, fileName), content);
        }

        return directory;
    }

    private static string FindTapesDirectory() =>
        Path.Combine(FindSeedJsonDirectory(), "tapes");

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

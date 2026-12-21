// Each way a tape file can be defective is reported by name, and the loader reads only *.json in
// file-name order and joins every defect of a file into the one refusal.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Tapes;
using Xunit;

namespace Soarscore.Application.Tests.Tapes;

public class TapeIntegrityTests
{
    private static TapeDocument Valid() => new()
    {
        Name = "Side",
        Unit = "m",
        Marks = [new TapeMarkDocument(1, 10), new TapeMarkDocument(2, 9)],
        OffTapeReading = 0,
    };

    [Fact]
    public void A_sound_tape_has_no_defects()
    {
        TapeIntegrity.Check("ok.json", Valid()).Should().BeEmpty();
    }

    [Fact]
    public void A_blank_name_or_unit_is_a_defect_naming_the_file()
    {
        TapeIntegrity.Check("t.json", Valid() with { Name = " " }).Should().Equal("t.json: tape has no name.");
        TapeIntegrity.Check("t.json", Valid() with { Unit = null }).Should().Equal("t.json: tape has no unit.");
    }

    [Fact]
    public void A_tape_with_no_marks_is_a_defect()
    {
        TapeIntegrity.Check("t.json", Valid() with { Marks = ImmutableArray<TapeMarkDocument>.Empty })
            .Should().Equal("t.json: tape has no marks.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_first_mark_that_is_not_positive_is_a_defect(int upTo)
    {
        var tape = Valid() with { Marks = [new TapeMarkDocument(upTo, 10)] };

        TapeIntegrity.Check("t.json", tape).Should().ContainSingle().Which.Should().Contain("mark 0 UpTo must be positive");
    }

    [Fact]
    public void A_mark_that_does_not_rise_above_the_one_before_is_a_defect_at_equal_and_below()
    {
        TapeIntegrity.Check("t.json", Valid() with { Marks = [new TapeMarkDocument(2, 10), new TapeMarkDocument(2, 9)] })
            .Should().ContainSingle().Which.Should().Contain("marks must ascend");
        TapeIntegrity.Check("t.json", Valid() with { Marks = [new TapeMarkDocument(2, 10), new TapeMarkDocument(1, 9)] })
            .Should().ContainSingle().Which.Should().Contain("marks must ascend");
    }

    [Fact]
    public void An_off_tape_reading_equal_to_a_mark_reading_is_a_defect()
    {
        TapeIntegrity.Check("t.json", Valid() with { OffTapeReading = 9 })
            .Should().ContainSingle().Which.Should().Contain("off-tape reading 9 repeats a mark's reading");
    }

    [Fact]
    public async Task The_loader_reads_only_json_files_in_file_name_order()
    {
        var directory = Directory.CreateTempSubdirectory("soarscore-tapes-");
        await File.WriteAllTextAsync(Path.Combine(directory.FullName, "b-tape.json"), """{"name":"B","unit":"m","marks":[{"upTo":1,"reading":5}]}""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.FullName, "a-tape.json"), """{"name":"A","unit":"m","marks":[{"upTo":1,"reading":5}]}""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.FullName, "notes.txt"), "not a tape", TestContext.Current.CancellationToken);

        var tapes = await TapeCatalogueLoader.LoadAsync(directory.FullName, TestContext.Current.CancellationToken);

        tapes.Select(t => t.Key).Should().Equal("a-tape", "b-tape");
    }

    [Fact]
    public async Task The_loader_reports_every_defect_of_a_file_in_one_refusal()
    {
        var directory = Directory.CreateTempSubdirectory("soarscore-tapes-");
        await File.WriteAllTextAsync(Path.Combine(directory.FullName, "bad.json"), """{"marks":[{"upTo":1,"reading":5}]}""", TestContext.Current.CancellationToken);

        var load = () => TapeCatalogueLoader.LoadAsync(directory.FullName, TestContext.Current.CancellationToken);

        (await load.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*bad.json: tape has no name.; bad.json: tape has no unit.*");
    }
}

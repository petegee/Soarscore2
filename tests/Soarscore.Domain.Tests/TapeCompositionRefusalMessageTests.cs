using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A refused tape names the band, the award boundary it straddles and the two awards either
/// side of that boundary, so an organiser can see which tape side cannot score the class.</summary>
public class TapeCompositionRefusalMessageTests
{
    private const string Straddled = "tapeComposition.straddledBand";

    private static readonly ImmutableArray<LookupRow> ThreeRows = [new(10m, 100m), new(20m, 50m), new(null, 0m)];

    private static readonly ImmutableArray<LookupRow> OneBoundedRow = [new(10m, 100m)];

    private static ReadingScale Tape(decimal? offScale, params (decimal UpTo, decimal Reading)[] marks) => new()
    {
        Unit = "m",
        Marks = [.. marks.Select(m => new ScaleMark(m.UpTo, m.Reading))],
        OffScaleReading = offScale,
    };

    private static void AssertRefusal(Result<ComposedReadingScale> result, string message)
    {
        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be(Straddled);
        result.Message.Should().Be(message);
    }

    [Fact]
    public void A_mark_band_over_the_first_row_boundary_names_that_row_and_the_next()
    {
        var tape = Tape(1m, (15m, 2m));

        AssertRefusal(
            TapeComposition.Compose(tape, "m", ThreeRows),
            "Reading 2 denotes [0, 15], which straddles the award boundary at 10 (100 vs 50).");
    }

    [Fact]
    public void A_mark_band_over_a_later_row_boundary_names_that_row_and_the_next()
    {
        var tape = Tape(1m, (10m, 3m), (25m, 2m));

        AssertRefusal(
            TapeComposition.Compose(tape, "m", ThreeRows),
            "Reading 2 denotes (10, 25], which straddles the award boundary at 20 (50 vs 0).");
    }

    [Fact]
    public void A_terminal_band_over_the_last_bounded_row_has_no_award_above()
    {
        var tape = Tape(9m, (5m, 1m));

        AssertRefusal(
            TapeComposition.Compose(tape, "m", OneBoundedRow),
            "Reading 9 denotes (5, inf), which straddles the award boundary at 10 (100 vs no award — beyond the award table).");
    }

    [Fact]
    public void A_band_past_the_end_of_a_bounded_award_table_is_refused_as_unawarded()
    {
        var tape = Tape(null, (10m, 1m), (20m, 2m));

        AssertRefusal(
            TapeComposition.Compose(tape, "m", OneBoundedRow),
            "Reading 2 denotes (10, 20], which lies beyond the award table's last boundary: nothing there awards it.");
    }

    [Fact]
    public void A_tape_without_an_off_scale_reading_cannot_leave_a_boundary_past_its_last_mark()
    {
        AssertRefusal(
            TapeComposition.Compose(Tape(null, (5m, 1m)), "m", ThreeRows),
            "No mark on this scale covers (5, inf), which straddles the award boundary at 10 (100 vs 50).");
        AssertRefusal(
            TapeComposition.Compose(Tape(null, (10m, 1m)), "m", ThreeRows),
            "No mark on this scale covers (10, inf), which straddles the award boundary at 20 (50 vs 0).");
        AssertRefusal(
            TapeComposition.Compose(Tape(null, (5m, 1m)), "m", OneBoundedRow),
            "No mark on this scale covers (5, inf), which straddles the award boundary at 10 (100 vs no award — beyond the award table).");
    }

    [Fact]
    public void A_tape_without_an_off_scale_reading_is_accepted_when_its_last_mark_meets_the_last_boundary()
    {
        var composed = TapeComposition.Compose(Tape(null, (10m, 1m)), "m", OneBoundedRow);

        composed.IsSuccess.Should().BeTrue();
        composed.Value.Awards.Should().ContainSingle().Which.Should().Be(new ReadingAward(1m, 0m, 10m, 100m));
    }

    [Fact]
    public void A_unit_mismatch_against_a_metric_with_no_unit_says_so()
    {
        var refused = TapeComposition.Compose(Tape(1m, (10m, 2m)), null, OneBoundedRow);

        refused.Code.Should().Be("tapeComposition.unitMismatch");
        refused.Message.Should().Be("The scale reads in 'm' but the metric declares '<no unit>'.");
    }

    [Fact]
    public void A_first_mark_at_zero_is_refused_as_not_advancing()
    {
        var refused = TapeComposition.Compose(Tape(1m, (0m, 2m)), "m", ThreeRows);

        refused.Code.Should().Be("tapeComposition.tapeNotMonotone");
    }
}

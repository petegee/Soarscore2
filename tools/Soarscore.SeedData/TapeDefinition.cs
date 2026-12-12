// A tape maps readings to inclusive distance bands, not points; the class table awards.
// OffTapeReading covers past the last mark, null where there is no such reading.

using System.Collections.Immutable;
using System.Globalization;

namespace Soarscore.SeedData;

/// <summary>
/// Every nose-to-spot distance in this mark's band reads <see cref="Reading"/>;
/// the terminal band is <see cref="TapeDefinition.OffTapeReading"/>'s, never a mark's.
/// </summary>
internal sealed record TapeMark(decimal? UpTo, decimal Reading);

/// <summary>
/// One side of the club's tape or a metre-marked instrument. <see cref="Unit"/> must
/// match the metric's unit wherever declared (checked at declaration).
/// </summary>
internal sealed record TapeDefinition
{
    public required string Name { get; init; }

    public required string Unit { get; init; }

    /// <summary>1..*, strictly ascending, every UpTo populated.</summary>
    public required ImmutableArray<TapeMark> Marks { get; init; }

    /// <summary>
    /// The distinguished reading denoting the (UpTo[last], inf) band, or null
    /// where the instrument has no beyond-the-tape reading.
    /// </summary>
    public decimal? OffTapeReading { get; init; }
}

/// <summary>
/// A tape's scale. Marks ascend; the close names the
/// beyond-the-tape reading or states there is none. Mirrors <see cref="Rows"/>.
/// </summary>
internal sealed class TapeMarks
{
    private readonly ImmutableArray<TapeMark>.Builder marks = ImmutableArray.CreateBuilder<TapeMark>();

    private TapeMarks(decimal upTo, decimal reading)
    {
        if (upTo <= 0)
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"tape-mark: first UpTo must be positive, was {upTo}."));
        this.marks.Add(new TapeMark(upTo, reading));
    }

    public static TapeMarks UpTo(decimal upTo, decimal reading) => new(upTo, reading);

    public TapeMarks ThenUpTo(decimal upTo, decimal reading)
    {
        if (upTo <= 0)
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"tape-mark: UpTo must be positive, was {upTo}."));
        if (upTo <= this.marks[^1].UpTo)
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"tape-mark: marks must ascend, was {this.marks[^1].UpTo} then {upTo}."));
        }

        this.marks.Add(new TapeMark(upTo, reading));
        return this;
    }

    /// <summary>Close with the distinguished beyond-the-tape reading.</summary>
    public ImmutableArray<TapeMark> OffTape(decimal reading) =>
        Close(reading);

    /// <summary>Close stating the instrument has no beyond-the-tape reading.</summary>
    public ImmutableArray<TapeMark> End() =>
        Close(null);

    private ImmutableArray<TapeMark> Close(decimal? offTapeReading)
    {
        var readings = this.marks.Select(m => m.Reading).ToArray();
        if (readings.Distinct().Count() != readings.Length)
            throw new InvalidOperationException("tape-mark: readings must be distinct — inversion needs them.");
        if (offTapeReading is not null && readings.Contains(offTapeReading.Value))
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"tape-mark: off-tape reading {offTapeReading} repeats a mark's reading."));
        }

        return this.marks.ToImmutable();
    }
}

/// <summary>Emission-time verification for one tape — the adoption-check half.</summary>
internal static class TapeIntegrity
{
    public static string[] Check(string fileName, TapeDefinition tape)
    {
        ArgumentNullException.ThrowIfNull(tape);
        var defects = new List<string>();
        if (string.IsNullOrWhiteSpace(tape.Name))
            defects.Add($"{fileName}: tape has no name.");
        if (string.IsNullOrWhiteSpace(tape.Unit))
            defects.Add($"{fileName}: tape has no unit.");
        if (tape.Marks.IsEmpty)
            defects.Add($"{fileName}: tape has no marks.");
        foreach (var (i, mark) in tape.Marks.Index())
        {
            if (mark.UpTo is null)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: mark {i} is unbounded — the terminal band belongs to offTapeReading."));
            else if (mark.UpTo <= 0)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: mark {i} UpTo must be positive, was {mark.UpTo}."));
            else if (i > 0 && tape.Marks[i - 1].UpTo is not null && mark.UpTo <= tape.Marks[i - 1].UpTo)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: marks must ascend, was {tape.Marks[i - 1].UpTo} then {mark.UpTo}."));
        }
        var readings = tape.Marks.Select(m => m.Reading).ToArray();
        if (readings.Distinct().Count() != readings.Length)
            defects.Add($"{fileName}: readings must be distinct — inversion needs them.");
        if (tape.OffTapeReading is not null && readings.Contains(tape.OffTapeReading.Value))
            defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: off-tape reading {tape.OffTapeReading} repeats a mark's reading."));
        return [.. defects];
    }
}

// A tape's marks. Mark i's band is (UpTo[i-1], UpTo[i]], the first [0, UpTo[0]], the terminal
// (UpTo[last], inf). Composition refuses rather than guesses where a band straddles two awards.

using System.Collections.Immutable;
using System.Globalization;

namespace Soarscore.Domain.PublishedClassDefinition;

/// <summary>A distance up to <see cref="UpTo"/> reads as <see cref="Reading"/>, a scale
/// position identifying a band, never a distance or award.</summary>
public sealed record ScaleMark(decimal UpTo, decimal Reading);

/// <summary>Marks in ascending distance order plus the reading beyond the last mark.</summary>
public sealed record ReadingScale
{
    /// <summary>The unit the marks' bands are stated in. Must equal the
    /// metric's declared unit at composition time.</summary>
    public required string Unit { get; init; }

    /// <summary>1..*, strictly ascending <see cref="ScaleMark.UpTo"/>.</summary>
    public required ImmutableArray<ScaleMark> Marks { get; init; }

    /// <summary>Reading beyond the last mark, or null where the instrument has none; never invented.
    /// Must differ from every mark's reading.</summary>
    public decimal? OffScaleReading { get; init; }

    /// <summary>Every reading the instrument can produce; capture requires exact membership.</summary>
    public ImmutableArray<decimal> ReadingSet =>
        OffScaleReading is { } offScale
            ? [.. Marks.Select(m => m.Reading), offScale]
            : [.. Marks.Select(m => m.Reading)];

    /// <summary>Exact membership in <see cref="ReadingSet"/>.</summary>
    public bool ContainsReading(decimal reading) =>
        OffScaleReading == reading || Marks.Any(m => m.Reading == reading);
}

/// <summary>A reading, its band (<see cref="LowerBound"/> exclusive except 0, null
/// <see cref="UpperBound"/> if unbounded) and the award for it.</summary>
public sealed record ReadingAward(decimal Reading, decimal LowerBound, decimal? UpperBound, decimal Points);

/// <summary>A tape composed with an award table, one <see cref="ReadingAward"/> per reading;
/// <see cref="Resolve"/> reads off the same rows.</summary>
public sealed record ComposedReadingScale
{
    public required ReadingScale Tape { get; init; }

    public required ImmutableArray<ReadingAward> Awards { get; init; }

    /// <summary>
    /// Read one award off the composed rows. Refuses a reading the tape has
    /// no mark for — never a guess, never a distance fallback.
    /// </summary>
    public Result<decimal> Resolve(decimal reading)
    {
        foreach (var award in Awards)
        {
            if (award.Reading == reading)
                return Result<decimal>.Success(award.Points);
        }

        return Result<decimal>.Failure(
            "tapeComposition.unknownReading",
            string.Create(CultureInfo.InvariantCulture, $"Reading {reading} is not on this scale's reading set."));
    }
}

/// <summary>Pure, total composition of a tape and award rows: every refusal is a named
/// <see cref="Result{T}"/> failure, never an approximation.</summary>
public static class TapeComposition
{
    /// <summary>The declaration-time gate: refuses a malformed scale, unit mismatch or straddling band.
    /// Rows must be ascending, unbounded last, and cover the tape including its terminal band.</summary>
    public static Result<ComposedReadingScale> Compose(
        ReadingScale tape,
        string? metricUnit,
        ImmutableArray<LookupRow> awardRows)
    {
        ArgumentNullException.ThrowIfNull(tape);

        if (tape.Marks.IsDefaultOrEmpty)
        {
            return Result<ComposedReadingScale>.Failure(
                "tapeComposition.tapeNotMonotone",
                "A reading scale carries at least one mark.");
        }

        foreach (var (i, scaleMark) in tape.Marks.Index())
        {
            var bound = scaleMark.UpTo;
            var previous = i == 0 ? 0m : tape.Marks[i - 1].UpTo;
            if (bound <= 0m || bound <= previous)
            {
                return Result<ComposedReadingScale>.Failure(
                    "tapeComposition.tapeNotMonotone",
                    string.Create(CultureInfo.InvariantCulture, $"Mark {i} (up to {bound}) does not advance the scale: ") +
                    "marks ascend strictly from 0.");
            }
        }

        var readings = new HashSet<decimal>();
        // HashSet.Add is the duplicate test: the first mark it rejects is the repeat.
        var repeated = tape.Marks.FirstOrDefault(mark => !readings.Add(mark.Reading));
        if (repeated is not null)
        {
            return Result<ComposedReadingScale>.Failure(
                "tapeComposition.repeatedReading",
                string.Create(CultureInfo.InvariantCulture, $"Reading {repeated.Reading} appears on more than one mark: ") +
                "inversion needs every reading to denote exactly one band.");
        }

        if (tape.OffScaleReading is { } offScale && !readings.Add(offScale))
        {
            return Result<ComposedReadingScale>.Failure(
                "tapeComposition.repeatedReading",
                string.Create(CultureInfo.InvariantCulture, $"The off-scale reading {offScale} collides with a mark's reading: ") +
                "the terminal band needs its own distinguished reading.");
        }

        if (!string.Equals(tape.Unit, metricUnit, StringComparison.Ordinal))
        {
            return Result<ComposedReadingScale>.Failure(
                "tapeComposition.unitMismatch",
                $"The scale reads in '{tape.Unit}' but the metric declares " +
                $"'{metricUnit ?? "<no unit>"}'.");
        }

        var awards = ImmutableArray.CreateBuilder<ReadingAward>();
        foreach (var (i, mark) in tape.Marks.Index())
        {
            var lower = i == 0 ? 0m : tape.Marks[i - 1].UpTo;
            var composed = ComposeBand(mark.Reading, lower, mark.UpTo, awardRows);
            if (composed.IsFailure)
                return Result<ComposedReadingScale>.Failure(composed.Code!, composed.Message!);
            awards.Add(composed.Value);
        }

        var lastUpTo = tape.Marks[^1].UpTo;
        if (tape.OffScaleReading is { } offScaleReading)
        {
            var terminal = ComposeBand(offScaleReading, lastUpTo, null, awardRows);
            if (terminal.IsFailure)
                return Result<ComposedReadingScale>.Failure(terminal.Code!, terminal.Message!);
            awards.Add(terminal.Value);
        }
        else
        {
            // With no terminal reading the rows end at the last mark, but an award boundary past it
            // would straddle an unreadable band, so refuse.
            var beyond = TerminalStraddler(lastUpTo, awardRows);
            if (beyond is { } refusal)
                return Result<ComposedReadingScale>.Failure(refusal.Code!, refusal.Message!);
        }

        return Result<ComposedReadingScale>.Success(new ComposedReadingScale
        {
            Tape = tape,
            Awards = awards.ToImmutable(),
        });
    }

    /// <summary>Takes the unit from the metric and the rows from the term.</summary>
    public static Result<ComposedReadingScale> Compose(
        ReadingScale tape,
        MetricDefinition metric,
        LookupTerm awardTable)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(awardTable);
        return Compose(tape, metric.Unit, awardTable.Rows);
    }

    /// <summary>Resolves one reading, composing first so a straddled pairing is refused as at
    /// declaration.</summary>
    public static Result<decimal> Resolve(
        ReadingScale tape,
        string? metricUnit,
        ImmutableArray<LookupRow> awardRows,
        decimal reading) =>
        Compose(tape, metricUnit, awardRows).Match(
            onSuccess: composed => composed.Resolve(reading),
            onFailure: failure => Result<decimal>.Failure(failure.Code!, failure.Message!));

    /// <summary>Convenience over <see cref="LookupTerm"/> and
    /// <see cref="MetricDefinition"/>.</summary>
    public static Result<decimal> Resolve(
        ReadingScale tape,
        MetricDefinition metric,
        LookupTerm awardTable,
        decimal reading)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(awardTable);
        return Resolve(tape, metric.Unit, awardTable.Rows, reading);
    }

    /// <summary>Refuses an award boundary past the last mark of a tape with no off-scale reading;
    /// null when there is none.</summary>
    private static Result<ReadingAward>? TerminalStraddler(decimal lastUpTo, ImmutableArray<LookupRow> awardRows)
    {
        decimal? hit = null;
        foreach (var row in awardRows)
        {
            if (row.UpTo is { } boundary && boundary > lastUpTo && (hit is null || boundary < hit))
                hit = boundary;
        }

        if (hit is not { } boundaryHit)
            return null;

        var owner = OwningRow(awardRows, boundaryHit);

        var below = owner >= 0 ? awardRows[owner].Points : awardRows[^1].Points;
        var above = owner >= 0 && owner + 1 < awardRows.Length
            ? awardRows[owner + 1].Points.ToString(CultureInfo.InvariantCulture)
            : "no award — beyond the award table";
        return Result<ReadingAward>.Failure(
            "tapeComposition.straddledBand",
            string.Create(CultureInfo.InvariantCulture, $"No mark on this scale covers ({lastUpTo}, inf), which straddles ") +
            string.Create(CultureInfo.InvariantCulture, $"the award boundary at {boundaryHit} ({below} vs {above})."));
    }

    // The first award row whose upper bound reaches the boundary, or -1 when none does.
    private static int OwningRow(ImmutableArray<LookupRow> awardRows, decimal boundary) =>
        awardRows.Index()
            .Where(row => row.Item.UpTo is not { } upTo || boundary <= upTo)
            .Select(row => row.Index)
            .FirstOrDefault(-1);

    /// <summary>Refuses a band with an award boundary strictly inside it or no table coverage;
    /// null <paramref name="upper"/> is the unbounded terminal band.</summary>
    private static Result<ReadingAward> ComposeBand(
        decimal reading,
        decimal lower,
        decimal? upper,
        ImmutableArray<LookupRow> awardRows)
    {
        decimal? straddler = null;
        foreach (var row in awardRows)
        {
            if (row.UpTo is not { } boundary)
                continue;
            if ((upper is { } u ? lower < boundary && boundary < u : lower < boundary)
                && (straddler is null || boundary < straddler))
            {
                straddler = boundary;
            }
        }

        if (straddler is { } hit)
        {
            // The awards either side of the straddled boundary: the row owning
            // the boundary itself, then the row above it.
            var owner = OwningRow(awardRows, hit);

            var below = owner >= 0 ? awardRows[owner].Points : awardRows[^1].Points;
            var above = owner >= 0 && owner + 1 < awardRows.Length
                ? awardRows[owner + 1].Points.ToString(CultureInfo.InvariantCulture)
                : "no award — beyond the award table";
            return Result<ReadingAward>.Failure(
                "tapeComposition.straddledBand",
                string.Create(CultureInfo.InvariantCulture, $"Reading {reading} denotes {BandText(lower, upper)}, which straddles ") +
                string.Create(CultureInfo.InvariantCulture, $"the award boundary at {hit} ({below} vs {above})."));
        }

        var award = AwardAt(awardRows, upper);
        if (award is null)
        {
            return Result<ReadingAward>.Failure(
                "tapeComposition.straddledBand",
                string.Create(CultureInfo.InvariantCulture, $"Reading {reading} denotes {BandText(lower, upper)}, which lies beyond ") +
                "the award table's last boundary: nothing there awards it.");
        }

        return Result<ReadingAward>.Success(new ReadingAward(reading, lower, upper, award.Value));
    }

    /// <summary>The first row covering the distance, or null past a bounded table's end.</summary>
    private static decimal? AwardAt(ImmutableArray<LookupRow> awardRows, decimal? distance)
    {
        foreach (var row in awardRows)
        {
            if (row.UpTo is null || distance <= row.UpTo)
                return row.Points;
        }

        return null;
    }

    private static string BandText(decimal lower, decimal? upper)
    {
        if (upper is not { } u)
        {
            return string.Create(CultureInfo.InvariantCulture, $"({lower}, inf)");
        }

        return lower == 0m ? string.Create(CultureInfo.InvariantCulture, $"[{lower}, {u}]") : string.Create(CultureInfo.InvariantCulture, $"({lower}, {u}]");
    }
}

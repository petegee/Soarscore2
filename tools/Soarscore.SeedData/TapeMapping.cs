// Catalogue to reading-scale snapshot, field for field, dropping the Name. A null
// UpTo is corrupt catalogue data and throws rather than guessing.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class TapeMapping
{
    public static ReadingScale ToReadingScale(this TapeDefinition tape)
    {
        ArgumentNullException.ThrowIfNull(tape);
        return new()
        {
            Unit = tape.Unit,
            Marks = [.. tape.Marks.Select(m => new ScaleMark(
                m.UpTo ?? throw new InvalidOperationException(
                    $"Tape '{tape.Name}' has an unbounded mark — the terminal band belongs to offTapeReading."),
                m.Reading))],
            OffScaleReading = tape.OffTapeReading,
        };
    }
}

// A served tape is picker source, never referenced: the chosen scale is copied into the
// competition's declared instrument. Unit is data, never a branch.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Tapes;

/// <summary>One mark on a served tape's scale, transcribed verbatim from the seed JSON.</summary>
public sealed record TapeMarkView(decimal UpTo, decimal Reading);

/// <summary>One served tape: the file stem as key plus the display scale.</summary>
public sealed record TapeView(
    string Key,
    string DisplayName,
    string Unit,
    ImmutableArray<TapeMarkView> Marks,
    decimal? OffTapeReading)
{
    /// <summary>The expected tape count. Bump it in the same change that adds a tape's seed JSON,
    /// so the catalogue never changes silently.</summary>
    public const int ExpectedTapeCount = 5;

    /// <summary>Transcribes to <see cref="ReadingScale"/>: marks and off-scale reading verbatim
    /// (null included), display name dropped.</summary>
    public ReadingScale ToReadingScale() =>
        new()
        {
            Unit = Unit,
            Marks = [.. Marks.Select(m => new ScaleMark(m.UpTo, m.Reading))],
            OffScaleReading = OffTapeReading,
        };
}

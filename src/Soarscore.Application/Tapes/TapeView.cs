// The served tape view — ss_tape-catalogue-on-the-wire.md WI-0/WI-2.
//
// A catalogue entry is picker source, never a referenced entity: the CD copies
// the chosen scale into DeclaredInstrument.Scale field-for-field (snapshot
// semantics, Competition.cs), so the view transcribes to ReadingScale by the
// WI-2 rules — marks verbatim as decimals, offTapeReading verbatim including
// null (the ALES M tape omits it: terminal band with no reading), Name dropped
// (display-only on the view; ReadingScale has no name member). The route key is
// the file stem (Key), stable and URL-safe; DisplayName is display-only.
//
// Generic core (NFR-1): unit is data, never a branch — no class names, no
// discipline branches here. This file must not reference Soarscore.SeedData
// (ClassDefinitionIngestion.cs precedent — port, don't reference).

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
    /// <summary>
    /// The pinned tape count (WI-0). A new instrument bumps this literal in the
    /// same commit that adds its seed JSON — the count moves only by an explicit
    /// catalogue change, never silently. Ported from the seed tool's
    /// TapeCorpus.ExpectedCount; tests pin against this, never the tools literal.
    /// </summary>
    public const int ExpectedTapeCount = 4;

    /// <summary>
    /// The WI-2 transcription to <see cref="ReadingScale"/>, closing
    /// TapeDefinition.cs:36-42's deferral: marks verbatim, off-scale reading
    /// verbatim including null, display name dropped.
    /// </summary>
    public ReadingScale ToReadingScale() =>
        new()
        {
            Unit = Unit,
            Marks = Marks.Select(m => new ScaleMark(m.UpTo, m.Reading)).ToImmutableArray(),
            OffScaleReading = OffTapeReading,
        };
}

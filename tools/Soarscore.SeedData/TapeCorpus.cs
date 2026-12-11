// Tapes (NZ.4.12, F3B.2.3 d, NZ.7.4(c)(i) and a plain measure), counted apart from
// Corpus.All. A new instrument is a new entry here and touches no class.

using System.Collections.Immutable;

namespace Soarscore.SeedData;

/// <summary>One tape definition and the file-name stem it is emitted under.</summary>
/// <param name="FileName">The tape's file-name stem.</param>
internal sealed record SeedTape(string FileName, TapeDefinition Tape);

internal static class TapeCorpus
{
    /// <summary>The pinned tape count: it moves only with an explicit catalogue change.</summary>
    public const int ExpectedCount = 5;

    public static ImmutableArray<SeedTape> All =>
    [
        new("tape-nz-f3j-side", SeedTapeNzF3JSide.Definition),
        new("tape-nz-f3j-hybrid", SeedTapeNzF3JHybrid.Definition),
        new("tape-nz-f3b-side", SeedTapeNzF3BSide.Definition),
        new("tape-nz-ales-m-10m", SeedTapeNzAlesM10M.Definition),
        new("tape-measure", SeedTapeMeasure.Definition),
    ];
}

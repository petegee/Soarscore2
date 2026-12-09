// NZ F3J hybrid landing entry — the club's "enter points to 2 m" practice on the
// F3J-graduated side of the tape: a landing within 2 m is entered as the points
// printed on the tape (100..91), a landing beyond 2 m as the whole metre
// (reading n is the band (n-1, n] m, so 3 is (2, 3] and 15 is (14, 15]).
//
// The cut-offs are NZ.4.12's, taken from SeedTapeNzF3JSide so there is one
// transcription of the table; only the reading labels differ. Reading 0 is the
// landing past the 15 m end, as on that side.
//
// Composes with SeedTapeNzF3JSide's lookups, sharing the boundaries of 50-f3j (F3J.10.5) and 79-nz-c-premier-duration (NZ.4.12):
// a reading past 2 m scores its band's award (reading 4 scores 85), not 4.

namespace Soarscore.SeedData;

internal static class SeedTapeNzF3JHybrid
{
    private const decimal PointsEntryLimitMetres = 2.0m;

    public static TapeDefinition Definition
    {
        get
        {
            var side = SeedTapeNzF3JSide.Definition;
            return side with
            {
                Name = "NZ F3J hybrid entry",
                Marks =
                [
                    .. side.Marks.Select(m => m.UpTo <= PointsEntryLimitMetres ? m : m with { Reading = decimal.Round(m.UpTo!.Value, MidpointRounding.ToEven) }),
                ],
            };
        }
    }
}

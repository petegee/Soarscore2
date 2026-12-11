// F3J side of the club's tape: NZ.4.12 (same as F3J.10.5) read backwards. Reading
// 0 is past 15 m, never the spot or "no measurement".

using System.Collections.Immutable;

namespace Soarscore.SeedData;

internal static class SeedTapeNzF3JSide
{
    // One literal, so the builder's OffTape() and OffTapeReading agree.
    private const decimal OffTape = 0;

    // Composes with 5.5.11.12 h, 5.5.12.11.2, F3B.2.3 d, NZ.4.13, NZ.7.4(c)(ii),
    // NZ.7.5(f), NZ.7.7(e)(v) and NZ.7.9(h)(ii).
    private static ImmutableArray<TapeMark> Marks =>
        TapeMarks
            .UpTo(0.2m, 100)
            .ThenUpTo(0.4m, 99)
            .ThenUpTo(0.6m, 98)
            .ThenUpTo(0.8m, 97)
            .ThenUpTo(1.0m, 96)
            .ThenUpTo(1.2m, 95)
            .ThenUpTo(1.4m, 94)
            .ThenUpTo(1.6m, 93)
            .ThenUpTo(1.8m, 92)
            .ThenUpTo(2.0m, 91)
            .ThenUpTo(3.0m, 90)
            .ThenUpTo(4.0m, 85)
            .ThenUpTo(5, 80)
            .ThenUpTo(6, 75)
            .ThenUpTo(7, 70)
            .ThenUpTo(8, 65)
            .ThenUpTo(9, 60)
            .ThenUpTo(10, 55)
            .ThenUpTo(11, 50)
            .ThenUpTo(12, 45)
            .ThenUpTo(13, 40)
            .ThenUpTo(14, 35)
            .ThenUpTo(15, 30)
            .OffTape(OffTape);

    public static TapeDefinition Definition => new()
    {
        Name = "NZ F3J side",
        Unit = "m",
        Marks = Marks,
        OffTapeReading = OffTape,
    };
}

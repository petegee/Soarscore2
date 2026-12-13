// F3B side of the club's double-sided tape: F3B.2.3 d read backwards. Printed in
// points per owner assertion; reading 0 is past 15 m, never the spot.

using System.Collections.Immutable;

namespace Soarscore.SeedData;

internal static class SeedTapeNzF3BSide
{
    // One literal, so the builder's OffTape() and OffTapeReading agree.
    private const decimal OffTape = 0;

    // Composes with 5.5.11.12 h, NZ.4.13, NZ.7.4(c)(ii), NZ.7.5(f), NZ.7.7(e)(v), NZ.7.9(h)(ii).
    private static ImmutableArray<TapeMark> Marks =>
        TapeMarks
            .UpTo(1m, 100)
            .ThenUpTo(2m, 95)
            .ThenUpTo(3m, 90)
            .ThenUpTo(4m, 85)
            .ThenUpTo(5m, 80)
            .ThenUpTo(6m, 75)
            .ThenUpTo(7m, 70)
            .ThenUpTo(8m, 65)
            .ThenUpTo(9m, 60)
            .ThenUpTo(10m, 55)
            .ThenUpTo(11m, 50)
            .ThenUpTo(12m, 45)
            .ThenUpTo(13m, 40)
            .ThenUpTo(14m, 35)
            .ThenUpTo(15m, 30)
            .OffTape(OffTape);

    // Refused, as one band straddles several awards: F3J.10.5, 5.5.12.11.2, NZ.4.12.
    public static TapeDefinition Definition => new()
    {
        Name = "NZ F3B side",
        Unit = "m",
        Marks = Marks,
        OffTapeReading = OffTape,
    };
}

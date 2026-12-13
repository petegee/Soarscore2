// ALES M 10 m tape, NZ.7.4(c)(i) (also cited NZ.3.12.1 a): reads metres,
// not points; the award table is NZ.4.13 via NZ.7.4(c)(ii).

using System.Collections.Immutable;

namespace Soarscore.SeedData;

internal static class SeedTapeNzAlesM10M
{
    // Composes with 5.5.11.12 h, NZ.7.4(c)(ii), NZ.7.6(c)(v) and NZ.7.9(h)(ii).
    private static ImmutableArray<TapeMark> Marks =>
        TapeMarks
            .UpTo(1, 1)
            .ThenUpTo(2, 2)
            .ThenUpTo(3, 3)
            .ThenUpTo(4, 4)
            .ThenUpTo(5, 5)
            .ThenUpTo(6, 6)
            .ThenUpTo(7, 7)
            .ThenUpTo(8, 8)
            .ThenUpTo(9, 9)
            .ThenUpTo(10, 10)
            .End();

    // Refused as straddling or past 10 m: F3J.10.5, F3B.2.3 d, 5.5.12.11.2, NZ.4.12,
    // NZ.7.5(f) and NZ.7.7(e)(v).
    public static TapeDefinition Definition => new()
    {
        Name = "ALES M 10 m tape",
        Unit = "m",
        Marks = Marks,
        // Deliberately null: nothing is printed past 10 m, matching End() above.
    };
}

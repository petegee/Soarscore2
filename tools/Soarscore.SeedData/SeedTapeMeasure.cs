// Generic centimetre tape to 15 m, covering every landing-table boundary. It reads
// metres; 0 means off-scale (15, inf). Marks are generated and integrity-checked.

using System.Collections.Immutable;

namespace Soarscore.SeedData;

internal static class SeedTapeMeasure
{
    // The off-scale reading is a single literal: the builder's OffTape() and
    // the stored OffTapeReading below must agree, so both name this const.
    private const decimal OffTape = 0;

    // Composes with F3J.10.5, F3B.2.3 d, 5.5.11.12 h, 5.5.12.11.2, NZ.4.12 and NZ.4.13,
    // NZ.5.5(f)(i), NZ.7.4(c)(ii), NZ.7.5(f), NZ.7.6(c)(v), NZ.7.7(e)(v), NZ.7.9(h)(ii).
    private static ImmutableArray<TapeMark> Marks
    {
        get
        {
            var scale = TapeMarks.UpTo(0.01m, 0.01m);
            foreach (var cm in Enumerable.Range(2, 1499))
            {
                var metres = cm / 100m;
                scale.ThenUpTo(metres, metres);
            }
            return scale.OffTape(OffTape);
        }
    }

    // Not the instrument NZ.7.4(c)(i) prescribes for Class M.
    public static TapeDefinition Definition => new()
    {
        Name = "Tape measure",
        Unit = "m",
        Marks = Marks,
        OffTapeReading = OffTape,
    };
}

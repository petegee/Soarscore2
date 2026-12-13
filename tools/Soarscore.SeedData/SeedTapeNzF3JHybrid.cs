// F3J side with points entry to 2 m, whole metres beyond. Cut-offs are NZ.4.12's (F3J.10.5's),
// taken from SeedTapeNzF3JSide; reading 0 is past 15 m.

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

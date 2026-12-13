// Rounding shared by flight selection, normalisation and measurement capture.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

internal static class RoundingSupport
{
    public static decimal ApplyRounding(decimal value, Rounding rounding) =>
        rounding.Mode switch
        {
            RoundingMode.Truncate => Truncate(value, rounding.Precision),
            RoundingMode.HalfUp => HalfUp(value, rounding.Precision),
            RoundingMode.Ceiling => Ceiling(value, rounding.Precision),
            _ => value,
        };

    private static decimal Truncate(decimal value, decimal precision)
    {
        var factor = 1m / precision;
        return Math.Truncate(value * factor) / factor;
    }

    private static decimal HalfUp(decimal value, decimal precision)
    {
        var factor = 1m / precision;
        return Math.Round(value * factor, MidpointRounding.AwayFromZero) / factor;
    }

    private static decimal Ceiling(decimal value, decimal precision)
    {
        var factor = 1m / precision;
        return Math.Ceiling(value * factor) / factor;
    }
}

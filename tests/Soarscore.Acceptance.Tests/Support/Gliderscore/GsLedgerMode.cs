// strict (default): any pending ledger entry fails; permanent ones are only reported.
// ledgered: parity subtracts the ledger. CI runs strict so a forgotten setting fails loudly.

using System.Diagnostics.CodeAnalysis;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public enum GsLedgerMode
{
    Strict,
    Ledgered,
}

public static class GsLedgerModeReader
{
    public const string EnvironmentVariableName = "SOARSCORE_GS_LEDGER_MODE";

    /// <summary>The mode the run asked for — strict unless overridden.</summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Environment-variable parsing: lowercases the authored SOARSCORE_GS_LEDGER_MODE value so the exhaustive switch matches the two documented spellings (\"strict\"/\"ledgered\") regardless of the operator's casing; the invariant-cased token is compared only against those two literals in this switch and an unknown token throws naming the variable, so no casing- or culture-sensitive decision consumes the normalisation.")]
    public static GsLedgerMode FromEnvironment()
    {
        var value = Environment.GetEnvironmentVariable(EnvironmentVariableName) ?? "strict";

        return value.Trim().ToLowerInvariant() switch
        {
            "strict" => GsLedgerMode.Strict,
            "ledgered" => GsLedgerMode.Ledgered,
            _ => throw new InvalidOperationException(
                $"Unknown {EnvironmentVariableName} '{value}'. Valid values are 'strict' and 'ledgered'."),
        };
    }
}

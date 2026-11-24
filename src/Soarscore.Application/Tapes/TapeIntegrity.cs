// Load-time tape integrity — ss_tape-catalogue-on-the-wire.md WI-0.
//
// Port of the seed tool's TapeIntegrity.Check (tools/Soarscore.SeedData/
// TapeDefinition.cs:126-155): the adoption-gate half for the read-only path.
// Every defect names the file; a null UpTo is refused (ScaleMark.UpTo is
// non-nullable decimal — a null mark bound cannot transcribe, so it fails fast
// here rather than guessing). No shipped tape trips this — every shipped file carries
// every mark bounded.

using System.Globalization;

namespace Soarscore.Application.Tapes;

/// <summary>Load-time verification for one tape file — the adoption-check half.</summary>
public static class TapeIntegrity
{
    public static string[] Check(string fileName, TapeDocument tape)
    {
        ArgumentNullException.ThrowIfNull(tape);
        var defects = new List<string>();
        if (string.IsNullOrWhiteSpace(tape.Name))
            defects.Add($"{fileName}: tape has no name.");
        if (string.IsNullOrWhiteSpace(tape.Unit))
            defects.Add($"{fileName}: tape has no unit.");
        if (tape.Marks.IsDefaultOrEmpty)
            defects.Add($"{fileName}: tape has no marks.");
        for (var i = 0; i < tape.Marks.Length; i++)
        {
            var mark = tape.Marks[i];
            if (mark.UpTo is null)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: mark {i} is unbounded — the terminal band belongs to offTapeReading."));
            else if (mark.UpTo <= 0)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: mark {i} UpTo must be positive, was {mark.UpTo}."));
            else if (i > 0 && tape.Marks[i - 1].UpTo is not null && mark.UpTo <= tape.Marks[i - 1].UpTo)
                defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: marks must ascend, was {tape.Marks[i - 1].UpTo} then {mark.UpTo}."));
        }
        var readings = tape.Marks.Select(m => m.Reading).ToArray();
        if (readings.Distinct().Count() != readings.Length)
            defects.Add($"{fileName}: readings must be distinct — inversion needs them.");
        if (tape.OffTapeReading is not null && readings.Contains(tape.OffTapeReading.Value))
            defects.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: off-tape reading {tape.OffTapeReading} repeats a mark's reading."));
        return [.. defects];
    }
}

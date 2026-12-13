// Load-time integrity gate for tapes; every defect names the file. A mark with a null UpTo
// bound cannot be transcribed, so it is refused rather than guessed.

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
        foreach (var (i, mark) in tape.Marks.Index())
        {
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

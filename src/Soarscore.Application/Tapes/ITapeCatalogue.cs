// The in-memory tape catalogue: frozen reference data, loaded once at startup, no store.
// A bad file throws so the host fails fast; the host skips a missing directory.

using System.Text.Json;

namespace Soarscore.Application.Tapes;

/// <summary>The loaded-once tape catalogue both tape queries resolve against.</summary>
public interface ITapeCatalogue
{
    IReadOnlyList<TapeView> All { get; }

    TapeView? Find(string key);
}

/// <summary>The singleton the host fills at startup; queries read it thereafter.</summary>
public sealed class TapeCatalogue : ITapeCatalogue
{
    private IReadOnlyList<TapeView> tapes = [];

    public IReadOnlyList<TapeView> All => this.tapes;

    public TapeView? Find(string key) =>
        this.tapes.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.Ordinal));

    /// <summary>Startup fill (and re-boot refill): wholesale replacement, no append.</summary>
    public void ReplaceAll(IReadOnlyList<TapeView> replacement) => this.tapes = replacement;
}

/// <summary>Parses and integrity-checks every <c>*.json</c> in a directory, in file-name
/// order; each view is keyed by file stem.</summary>
public static class TapeCatalogueLoader
{
    /// <summary>Loads every tape file in <paramref name="directory"/>; throws, naming the file,
    /// if one is malformed or fails the integrity check.</summary>
    public static async Task<IReadOnlyList<TapeView>> LoadAsync(
        string directory, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"Tape catalogue directory '{directory}' does not exist — the host checks before calling LoadAsync, so this is a wiring error.");
        }

        var tapes = new List<TapeView>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            var fileName = Path.GetFileName(file);
            var json = await File.ReadAllTextAsync(file, cancellationToken);

            TapeDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<TapeDocument>(json, TapeIngestion.Options);
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException(
                    $"Tape catalogue file '{fileName}' is not valid tape JSON: {exception.Message}", exception);
            }

            if (document is null)
            {
                throw new InvalidOperationException($"Tape catalogue file '{fileName}' deserialised to null.");
            }

            var defects = TapeIntegrity.Check(fileName, document);
            if (defects.Length > 0)
            {
                throw new InvalidOperationException(
                    $"Tape catalogue file '{fileName}' failed integrity: {string.Join("; ", defects)}");
            }

            tapes.Add(new TapeView(
                Path.GetFileNameWithoutExtension(file),
                document.Name!,
                document.Unit!,
                [.. document.Marks.Select(m => new TapeMarkView(m.UpTo!.Value, m.Reading))],
                document.OffTapeReading));
        }

        return tapes;
    }
}

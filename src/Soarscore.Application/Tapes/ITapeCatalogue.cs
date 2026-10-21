// The in-memory tape catalogue — ss_tape-catalogue-on-the-wire.md WI-2/WI-3.
//
// No streams, no read model, no command: the catalogue is frozen reference
// data loaded once at startup (TapeCatalogueHost) and served read-only by
// FindTapes/GetTape. The catalogue has no store interaction anywhere in its
// path, so no backend adds signal — sqlite-only acceptance by construction.
//
// Failure semantics mirror ClassCorpusSeeder: the corpus is frozen, so a file
// that fails to deserialise or trips the integrity gate is a programming
// error — LoadAsync throws naming the file and the host fails fast before
// Kestrel accepts a request. A missing directory is NOT an error here: the
// host checks first and skips with an empty catalogue (bare-`dotnet-run`
// precedent). Re-boot reloads from disk — a safe no-op, there being no store
// to append to.

using System.Collections.Immutable;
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
    public void ReplaceAll(IReadOnlyList<TapeView> tapes) => this.tapes = tapes;
}

/// <summary>
/// Directory mechanics for the catalogue: every <c>*.json</c> file in
/// <paramref name="directory"/>, in file-name order, parsed through
/// <see cref="TapeIngestion.Options"/> and gated through
/// <see cref="TapeIntegrity.Check"/>. The view key is the file stem.
/// </summary>
public static class TapeCatalogueLoader
{
    /// <summary>Loads every tape file in <paramref name="directory"/> into a view.</summary>
    /// <exception cref="DirectoryNotFoundException">
    /// <paramref name="directory"/> does not exist — the host decides skip-vs-load
    /// by checking first, so reaching here without a directory is a misconfiguration.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A file is malformed JSON, deserialises to null, or trips the integrity
    /// gate. Each names the offending file.
    /// </exception>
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

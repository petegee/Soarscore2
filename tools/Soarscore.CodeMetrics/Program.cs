using System.Text.Json;
using Soarscore.CodeMetrics;

// Usage: Soarscore.CodeMetrics <repository-root>
// Prints {"files": {"<relative path>": {"cyclomatic": n, "lines": n}}} to stdout,
// paths sorted ordinally, so two runs over the same tree are byte-identical.
if (args.Length != 1 || !Directory.Exists(args[0]))
{
    await Console.Error.WriteLineAsync("usage: Soarscore.CodeMetrics <repository-root>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var measured = new SortedDictionary<string, FileMetrics>(StringComparer.Ordinal);
foreach (var file in SourceFiles.Find(root))
{
    var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
    measured[relative] = FileMetrics.Measure(await File.ReadAllTextAsync(file));
}

await using var output = Console.OpenStandardOutput();
await using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
{
    writer.WriteStartObject();
    writer.WriteStartObject("files");
    foreach (var (path, metrics) in measured)
    {
        writer.WriteStartObject(path);
        writer.WriteNumber("cyclomatic", metrics.Cyclomatic);
        writer.WriteNumber("lines", metrics.Lines);
        writer.WriteEndObject();
    }

    writer.WriteEndObject();
    writer.WriteEndObject();
}

await output.WriteAsync("\n"u8.ToArray());
return 0;

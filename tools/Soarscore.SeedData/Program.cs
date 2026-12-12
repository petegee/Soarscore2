// Emits canonical JSON for the seed classes and tapes after round-trip, source-gen,
// depth, count and tape checks. dotnet run --project tools/Soarscore.SeedData [-- <repo-root>]

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using ScoreTerm = Soarscore.Domain.PublishedClassDefinition.ScoreTerm;

var repoRoot = args.Length > 0 ? args[0] : FindRepoRoot();
var outputDirectory = Path.Combine(repoRoot, "tools", "Soarscore.SeedData", "json");
Directory.CreateDirectory(outputDirectory);

var failures = new List<string>();
var maxDepthSeen = 0;

if (Corpus.All.Length != Corpus.ExpectedCount)
    failures.Add($"class corpus holds {Corpus.All.Length} definitions, expected {Corpus.ExpectedCount} — no delta allowed from the tape story.");
if (TapeCorpus.All.Length != TapeCorpus.ExpectedCount)
    failures.Add($"tape catalogue holds {TapeCorpus.All.Length} tapes, expected {TapeCorpus.ExpectedCount}.");

Console.WriteLine($"Emitting {Corpus.All.Length} definitions and {TapeCorpus.All.Length} tapes to {outputDirectory}");
Console.WriteLine();
Console.WriteLine($"{"class",-18} {"tasks",5} {"terms",6} {"depth",5} {"bytes",8}  content hash");

foreach (var stale in Directory.GetFiles(outputDirectory, "*.json", SearchOption.TopDirectoryOnly))
    File.Delete(stale);

foreach (var (fileName, definition) in Corpus.All)
{
    var canonical = JsonSerializer.Serialize(definition, SoarscoreJson.Canonical);
    await File.WriteAllTextAsync(Path.Combine(outputDirectory, fileName + ".json"), canonical + "\n");

    // 2. Round trip, read back through the INGESTION options — the ones a POSTed
    //    definition would meet — and re-emitted canonically.
    var reread = JsonSerializer.Deserialize<ClassDefinition>(canonical, SoarscoreJson.Ingestion)
                 ?? throw new InvalidOperationException($"{fileName}: deserialised to null.");
    var reemitted = JsonSerializer.Serialize(reread, SoarscoreJson.Canonical);
    if (!string.Equals(canonical, reemitted, StringComparison.Ordinal))
        failures.Add($"{fileName}: round trip is not byte-identical.");

    // 3. Source generation, both directions.
    var generated = JsonSerializer.Serialize(definition, SoarscoreJson.SourceGenerated);
    if (!string.Equals(canonical, generated, StringComparison.Ordinal))
        failures.Add($"{fileName}: source-generated output differs from reflection.");

    var generatedRead = JsonSerializer.Deserialize<ClassDefinition>(canonical, SoarscoreJson.SourceGenerated)
                        ?? throw new InvalidOperationException($"{fileName}: source-generated read returned null.");
    if (!string.Equals(canonical, JsonSerializer.Serialize(generatedRead, SoarscoreJson.Canonical), StringComparison.Ordinal))
        failures.Add($"{fileName}: source-generated read differs from reflection.");

    // 4. Depth, against the ADR-0002 §4 input limit.
    using var document = JsonDocument.Parse(canonical);
    var depth = Depth(document.RootElement);
    maxDepthSeen = Math.Max(maxDepthSeen, depth);
    if (depth >= SoarscoreJson.IngestionMaxDepth)
        failures.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: nesting depth {depth} reaches the ingestion limit of {SoarscoreJson.IngestionMaxDepth}."));

    var hashable = JsonSerializer.Serialize(definition, SoarscoreJson.Hashable);
    var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashable)))[..16];

    var tasks = definition.Phases.Sum(p => p.Tasks.Length);
    var terms = definition.Phases.Sum(p => p.Tasks.Sum(t => t.Score.Sum(Count) + t.ScoreNormalised.Sum(Count)));

    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{fileName,-18} {tasks,5} {terms,6} {depth,5} {hashable.Length,8}  {hash}"));
}

Console.WriteLine();
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"deepest path {maxDepthSeen} against an ingestion limit of {SoarscoreJson.IngestionMaxDepth}"));

// A subdirectory of their own: readers enumerate the class directory expecting
// every *.json to be a ClassDefinition, and a tape is not one.
var tapeDirectory = Path.Combine(outputDirectory, "tapes");
Directory.CreateDirectory(tapeDirectory);

Console.WriteLine();
Console.WriteLine($"{"tape",-18} {"marks",5} {"depth",5} {"bytes",8}  content hash");

foreach (var stale in Directory.GetFiles(tapeDirectory, "*.json", SearchOption.TopDirectoryOnly))
    File.Delete(stale);

foreach (var (fileName, tape) in TapeCorpus.All)
{
    foreach (var defect in TapeIntegrity.Check(fileName, tape))
        failures.Add(defect);

    var canonical = JsonSerializer.Serialize(tape, SoarscoreJson.Canonical);
    await File.WriteAllTextAsync(Path.Combine(tapeDirectory, fileName + ".json"), canonical + "\n");

    // 2. Round trip, read back through the INGESTION options.
    var reread = JsonSerializer.Deserialize<TapeDefinition>(canonical, SoarscoreJson.Ingestion)
                 ?? throw new InvalidOperationException($"{fileName}: deserialised to null.");
    var reemitted = JsonSerializer.Serialize(reread, SoarscoreJson.Canonical);
    if (!string.Equals(canonical, reemitted, StringComparison.Ordinal))
        failures.Add($"{fileName}: round trip is not byte-identical.");

    // 3. Source generation, both directions.
    var generated = JsonSerializer.Serialize(tape, SoarscoreJson.SourceGenerated);
    if (!string.Equals(canonical, generated, StringComparison.Ordinal))
        failures.Add($"{fileName}: source-generated output differs from reflection.");

    var generatedRead = JsonSerializer.Deserialize<TapeDefinition>(canonical, SoarscoreJson.SourceGenerated)
                        ?? throw new InvalidOperationException($"{fileName}: source-generated read returned null.");
    if (!string.Equals(canonical, JsonSerializer.Serialize(generatedRead, SoarscoreJson.Canonical), StringComparison.Ordinal))
        failures.Add($"{fileName}: source-generated read differs from reflection.");

    // 4. Depth, against the ADR-0002 §4 input limit.
    using var document = JsonDocument.Parse(canonical);
    var depth = Depth(document.RootElement);
    maxDepthSeen = Math.Max(maxDepthSeen, depth);
    if (depth >= SoarscoreJson.IngestionMaxDepth)
        failures.Add(string.Create(CultureInfo.InvariantCulture, $"{fileName}: nesting depth {depth} reaches the ingestion limit of {SoarscoreJson.IngestionMaxDepth}."));

    var hashable = JsonSerializer.Serialize(tape, SoarscoreJson.Hashable);
    var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashable)))[..16];

    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{fileName,-18} {tape.Marks.Length,5} {depth,5} {hashable.Length,8}  {hash}"));
}

Console.WriteLine();
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"deepest path {maxDepthSeen} against an ingestion limit of {SoarscoreJson.IngestionMaxDepth}"));
Console.WriteLine($"class corpus {Corpus.All.Length} (expected {Corpus.ExpectedCount}), tape catalogue {TapeCorpus.All.Length} (expected {TapeCorpus.ExpectedCount})");

if (failures.Count > 0)
{
    Console.WriteLine();
    foreach (var failure in failures)
        Console.WriteLine("FAIL  " + failure);
    return 1;
}

Console.WriteLine("all checks passed: round trip byte-identical, source generation agrees, depth within limit, counts pinned, tapes integral");
return 0;

static int Count(ScoreTerm term) => term switch
{
    ConditionalTerm conditional => 1 + Count(conditional.Then) + (conditional.Else is null ? 0 : Count(conditional.Else)),
    _ => 1,
};

static int Depth(JsonElement element) => element.ValueKind switch
{
    JsonValueKind.Object => 1 + element.EnumerateObject().Select(p => Depth(p.Value)).DefaultIfEmpty(0).Max(),
    JsonValueKind.Array => 1 + element.EnumerateArray().Select(Depth).DefaultIfEmpty(0).Max(),
    _ => 0,
};

static string FindRepoRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    // .git is a *file* (gitdir pointer) in a linked worktree — accept either
    // shape or every worktree run needs the manual first-argument fallback.
    while (directory is not null
           && !(Directory.Exists(Path.Combine(directory.FullName, ".git"))
                || File.Exists(Path.Combine(directory.FullName, ".git"))))
    {
        directory = directory.Parent;
    }

    return directory?.FullName
           ?? throw new InvalidOperationException("Could not find the repository root; pass it as the first argument.");
}

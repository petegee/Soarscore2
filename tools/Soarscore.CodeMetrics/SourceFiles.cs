namespace Soarscore.CodeMetrics;

internal static class SourceFiles
{
    // Tests are never measured (fixtures and scenarios are long by design);
    // build output, hidden folders and the graph output are not source.
    private static readonly HashSet<string> SkippedFolders =
        new(["tests", "bin", "obj", "graphify-out"], StringComparer.Ordinal);

    public static IEnumerable<string> Find(string root) =>
        Directory.EnumerateFiles(root, "*.cs")
            .Concat(Directory.EnumerateDirectories(root)
                .Where(IsSourceFolder)
                .SelectMany(directory => Find(directory)));

    private static bool IsSourceFolder(string directory)
    {
        var name = Path.GetFileName(directory);
        return !name.StartsWith('.') && !SkippedFolders.Contains(name);
    }
}

namespace Soarscore.SeedData;

/// <summary>Locates the checked-in seed JSON corpus from a test's base directory.</summary>
internal static class SeedCorpusLocation
{
    /// <summary>The <c>json/</c> directory of the seed tool in the enclosing repository checkout.</summary>
    public static string FindJsonDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !IsRepositoryRoot(directory.FullName))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("Could not find the repository root from the test's base directory.")
            : Path.Combine(directory.FullName, "tools", "Soarscore.SeedData", "json");
    }

    // .git is a file (a gitdir pointer) in a linked worktree, so accept either shape.
    private static bool IsRepositoryRoot(string path) =>
        Directory.Exists(Path.Combine(path, ".git")) || File.Exists(Path.Combine(path, ".git"));
}

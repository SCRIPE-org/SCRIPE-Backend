namespace Entitlements.Application.Tests;

/// <summary>
/// Locates files in the repository working tree from a test's output directory.
/// Used by regression tests that must parse module SOURCE TEXT directly (e.g. to detect
/// C# indexer-initializer duplicate keys, which the compiler does not flag and which are
/// no longer visible once collapsed into a runtime Dictionary).
/// </summary>
internal static class RepoSourceLocator
{
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
            && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
        )
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException(
                "Could not locate SCRIPE-Backend.slnx or SCRIPE-Backend.slnx by walking up from the test assembly's base "
                    + $"directory ({AppContext.BaseDirectory})."
            );
        }

        return dir.FullName;
    }

    public static string Find(params string[] relativePathSegments)
    {
        var path = FindRepoRoot();
        foreach (var segment in relativePathSegments)
        {
            path = Path.Combine(path, segment);
        }

        return path;
    }
}

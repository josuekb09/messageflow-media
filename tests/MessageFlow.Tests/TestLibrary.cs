using System.IO;

namespace MessageFlow.Tests;

/// <summary>
/// Finds the real library database for read-only checks. Builds can live outside the repository
/// (E:\Cache\mf\artifacts), so MF_LIBRARY_DB is read first; otherwise the folders above the test
/// binaries are searched for database\messageflow.db, as before.
/// </summary>
internal static class TestLibrary
{
    public static string? Find()
    {
        var configured = Environment.GetEnvironmentVariable("MF_LIBRARY_DB");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return configured;
        }

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "database", "messageflow.db");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}

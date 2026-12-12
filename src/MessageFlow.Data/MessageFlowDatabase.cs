using Microsoft.Data.Sqlite;

namespace MessageFlow.Data;

public static class MessageFlowDatabase
{
    public const string DatabaseFolderName = "database";
    public const string DatabaseFileName = "messageflow.db";
    public const string AppDataProductFolderName = "MessageFlow Media";
    public const string PreferredDataDriveLetter = "D";
    public const string UserDataFolderName = "MessageFlowMedia";

    public static string DefaultDatabasePath =>
        ResolveDefaultDatabasePath();

    public static string ExecutableDatabasePath =>
        Path.Combine(AppContext.BaseDirectory, DatabaseFolderName, DatabaseFileName);

    /// <summary>
    /// Writable data root used when the install folder itself cannot be written, for example an
    /// all-users install under Program Files. It stays on D: (or another non-system drive) when
    /// one exists so data from earlier installs, which always lived there, is still found.
    /// </summary>
    public static string UserDataRoot =>
        Path.Combine(GetPreferredDataDriveRoot(), UserDataFolderName);

    public static string UserDataDatabasePath =>
        Path.Combine(UserDataRoot, DatabaseFolderName, DatabaseFileName);

    public static string UserSettingsDirectory
    {
        get
        {
            var executableSettings = Path.Combine(AppContext.BaseDirectory, "settings");
            if (IsAllowedDataPath(executableSettings) &&
                DirectoryIsWritable(AppContext.BaseDirectory))
            {
                return executableSettings;
            }

            return Path.Combine(UserDataRoot, "settings");
        }
    }

    /// <summary>
    /// Writable folder beside the settings folder for files the operator creates or MessageFlow
    /// derives: the Bible search index, saved free pages and their copied media. Nothing here is
    /// part of the library database, which this folder never touches.
    /// </summary>
    public static string UserContentDirectory
    {
        get
        {
            var settings = UserSettingsDirectory;
            var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(settings)) ?? UserDataRoot;
            return Path.Combine(parent, "user-content");
        }
    }

    /// <summary>
    /// Legacy name for <see cref="UserDataDatabasePath"/>.
    /// </summary>
    public static string AppDataDatabasePath => UserDataDatabasePath;

    public static string CreateMissingDatabaseMessage(string databasePath)
    {
        return
            $"The MessageFlow database file is missing:{Environment.NewLine}{Environment.NewLine}" +
            $"{databasePath}{Environment.NewLine}{Environment.NewLine}" +
            "Re-run MessageFlowMediaSetup.exe, or copy messageflow.db into the database folder that MessageFlow is using.";
    }

    /// <summary>
    /// How long a statement that meets another connection's lock keeps retrying before failing
    /// with SQLite Error 5. Microsoft.Data.Sqlite implements this wait itself, synchronously, even
    /// for async calls, so a query issued from the UI thread freezes the UI for up to this long.
    /// Raising it trades "database is locked" for a longer freeze; long writers are instead kept
    /// out of interactive use (see the startup gate in App.OnStartup).
    /// </summary>
    public const int LockWaitSeconds = 30;

    /// <summary>
    /// The one place app connections to the MessageFlow database are described, so EF Core and
    /// every raw SqliteConnection share the same lock-wait behavior.
    /// </summary>
    public static string CreateConnectionString(
        string databasePath,
        SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate)
    {
        var resolvedMode = mode;
        if (mode == SqliteOpenMode.ReadWriteCreate && File.Exists(databasePath))
        {
            resolvedMode = SqliteOpenMode.ReadWrite;
        }

        if (resolvedMode != SqliteOpenMode.ReadOnly &&
            File.Exists(databasePath) &&
            (!DatabaseFileIsWritable(databasePath) || !DirectoryIsWritable(Path.GetDirectoryName(databasePath) ?? string.Empty)))
        {
            resolvedMode = SqliteOpenMode.ReadOnly;
        }

        return new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = resolvedMode,
            DefaultTimeout = LockWaitSeconds,
            Pooling = true
        }.ToString();
    }

    /// <summary>
    /// True when <paramref name="path"/> is inside a OneDrive-synced folder. OneDrive can leave a
    /// large database cloud-only (downloaded on first open) or lock it while syncing.
    /// </summary>
    public static bool IsInsideOneDrive(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            foreach (var variable in new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" })
            {
                var root = Environment.GetEnvironmentVariable(variable);
                if (!string.IsNullOrWhiteSpace(root) &&
                    fullPath.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return fullPath.Contains($"{Path.DirectorySeparatorChar}OneDrive{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                   fullPath.Contains($"{Path.DirectorySeparatorChar}OneDrive - ", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void EnsureDatabaseDirectory(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>
    /// A data path is usable when it is valid and its folder can be written, on any drive.
    /// </summary>
    public static bool IsAllowedDataPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            return !string.IsNullOrEmpty(directory) && DirectoryIsWritable(directory);
        }
        catch
        {
            return false;
        }
    }

    public static void WriteLibraryInventory(string databasePath, Action<string> log)
    {
        try
        {
            var connectionString = CreateConnectionString(databasePath, SqliteOpenMode.ReadOnly);

            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            using (var sermonCommand = connection.CreateCommand())
            {
                sermonCommand.CommandText =
                    """
                    SELECT COALESCE(s.Language, '(null)'), COALESCE(a.DisplayName, 'Unknown'), COUNT(*)
                    FROM Sermons s
                    LEFT JOIN Authors a ON a.Id = s.AuthorId
                    GROUP BY s.Language, a.DisplayName
                    ORDER BY s.Language, a.DisplayName
                    """;
                using var reader = sermonCommand.ExecuteReader();
                var parts = new List<string>();
                while (reader.Read())
                {
                    parts.Add($"{reader.GetString(0)} ({reader.GetString(1)})={reader.GetInt64(2)}");
                }

                log(parts.Count == 0
                    ? "Library inventory: no sermons found."
                    : "Library inventory sermons: " + string.Join(", ", parts));
            }

            using (var bibleCommand = connection.CreateCommand())
            {
                bibleCommand.CommandText =
                    """
                    SELECT COALESCE(Language, '(null)'), COALESCE(Abbreviation, ''), COALESCE(Name, '')
                    FROM BibleTranslations
                    ORDER BY Language, Abbreviation
                    """;
                using var reader = bibleCommand.ExecuteReader();
                var parts = new List<string>();
                while (reader.Read())
                {
                    var abbreviation = reader.GetString(1);
                    var name = reader.GetString(2);
                    parts.Add($"{reader.GetString(0)}:{abbreviation} ({name})");
                }

                log(parts.Count == 0
                    ? "Library inventory: no Bible translations found."
                    : "Library inventory Bibles: " + string.Join(", ", parts));
            }

            using (var songCommand = connection.CreateCommand())
            {
                songCommand.CommandText =
                    """
                    SELECT COALESCE(Language, '(null)'), COUNT(*)
                    FROM Songs
                    WHERE IsActive = 1
                    GROUP BY Language
                    ORDER BY Language
                    """;
                using var reader = songCommand.ExecuteReader();
                var parts = new List<string>();
                while (reader.Read())
                {
                    parts.Add($"{reader.GetString(0)}={reader.GetInt64(1)}");
                }

                log(parts.Count == 0
                    ? "Library inventory: no songs found."
                    : "Library inventory songs: " + string.Join(", ", parts));
            }
        }
        catch (Exception ex)
        {
            log($"Library inventory could not be read: {ex.Message}");
        }
    }

    private static string ResolveDefaultDatabasePath()
    {
        // The app's own installed database always wins when it can be written. Comparing sizes
        // against it once let an older, larger MessageFlowMedia folder on another drive outrank
        // a fresh install, so the size comparison below is only a fallback.
        var executableDatabasePath = ExecutableDatabasePath;
        if (File.Exists(executableDatabasePath) &&
            new FileInfo(executableDatabasePath).Length > 0 &&
            IsAllowedDataPath(executableDatabasePath))
        {
            return executableDatabasePath;
        }

        var candidates = EnumerateDatabaseCandidates().ToList();
        var existing = candidates
            .Where(path => File.Exists(path) && IsAllowedDataPath(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => new FileInfo(path))
            .Where(info => info.Exists && info.Length > 0)
            .OrderByDescending(info => info.Length)
            .ThenByDescending(info => info.LastWriteTimeUtc)
            .ToList();

        if (existing.Count > 0)
        {
            return existing[0].FullName;
        }

        // The bundled database sits in a folder this user cannot write, so work on a copy.
        if (File.Exists(executableDatabasePath) && !IsAllowedDataPath(executableDatabasePath))
        {
            EnsureDatabaseDirectory(UserDataDatabasePath);
            if (!File.Exists(UserDataDatabasePath))
            {
                try
                {
                    File.Copy(executableDatabasePath, UserDataDatabasePath, overwrite: false);
                }
                catch (IOException) when (File.Exists(UserDataDatabasePath))
                {
                }
            }

            return UserDataDatabasePath;
        }

        if (IsAllowedDataPath(executableDatabasePath) &&
            DirectoryIsWritable(Path.GetDirectoryName(executableDatabasePath) ?? AppContext.BaseDirectory))
        {
            return executableDatabasePath;
        }

        return UserDataDatabasePath;
    }

    private static IEnumerable<string> EnumerateDatabaseCandidates()
    {
        yield return ExecutableDatabasePath;

        var solutionRoot = FindSolutionRoot();
        if (!string.IsNullOrWhiteSpace(solutionRoot))
        {
            yield return Path.Combine(solutionRoot, DatabaseFolderName, DatabaseFileName);
        }

        yield return UserDataDatabasePath;
    }

    private static string GetPreferredDataDriveRoot()
    {
        var preferred = PreferredDataDriveLetter + @":\";
        if (Directory.Exists(preferred))
        {
            return preferred;
        }

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType is not (DriveType.Fixed or DriveType.Removable))
            {
                continue;
            }

            if (!IsSystemCDrive(drive.RootDirectory.FullName))
            {
                return drive.RootDirectory.FullName;
            }
        }

        // A computer with only a system drive. The old fallback named D: here even when it did
        // not exist, so the app could not start; the user's local app data is always writable.
        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    private static bool IsSystemCDrive(string path)
    {
        var root = Path.GetPathRoot(path);
        return string.Equals(root, @"C:\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when the database file can be opened for writing: not marked read-only, not denied
    /// by permissions, and not held exclusively by another program. It only opens and closes the
    /// file, so it stays fast and leaves the contents and timestamps untouched.
    /// </summary>
    public static bool DatabaseFileIsWritable(string databasePath)
    {
        try
        {
            using var stream = new FileStream(
                databasePath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// True when a small file can be created and deleted in <paramref name="directory"/>. SQLite
    /// needs this beside the database for its journal, so a writable database file alone is
    /// not enough.
    /// </summary>
    public static bool DirectoryIsWritable(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probePath = Path.Combine(directory, $".mf-write-{Guid.NewGuid():N}");
            File.WriteAllText(probePath, "ok");
            File.Delete(probePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MessageFlow.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

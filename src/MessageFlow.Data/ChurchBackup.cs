using System.IO.Compression;
using MessageFlow.Data.ChurchSongs;

namespace MessageFlow.Data;

/// <summary>
/// 1.0.13 F6: what the church made itself (settings, favourites, history, church songs), kept apart
/// from the library so an update, a reinstallation or a damaged disk does not lose it. One small zip
/// a week in the church-song backup folder, the last 8 kept. Nothing is ever sent anywhere.
/// </summary>
public sealed class ChurchBackup(string databasePath, string settingsDirectory, ChurchSongStore songs)
{
    public const string PreviousLibraryName = "messageflow-previous.db";

    /// <summary>Not settings: the PIN (nobody must be locked out by an old copy) and what only matters today.</summary>
    private static readonly string[] NotCopied = ["admin-pin.txt", "session.json", "projected-today.json"];

    public string StatePath => Path.Combine(songs.Directory, "user-state.json");

    /// <summary>The library of the version before, put aside by the installer (see messageflow.iss).</summary>
    public string PreviousLibraryPath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, PreviousLibraryName);

    /// <summary>
    /// At startup: a library that was just installed receives the favourites and the history of the
    /// one it replaced, or of the last copy when there is none. Returns the lines added.
    /// </summary>
    public int BringBackAfterInstallation(Action<string> log)
    {
        var added = 0;
        var hasPrevious = File.Exists(PreviousLibraryPath);
        if (UserState.IsNewLibrary(databasePath))
        {
            UserState? state = null;
            if (hasPrevious)
            {
                try
                {
                    state = UserState.Read(PreviousLibraryPath);
                }
                catch (Microsoft.Data.Sqlite.SqliteException ex)
                {
                    log($"The previous library cannot be read ({ex.Message}); the last copy of the favourites is used.");
                }
            }

            state ??= UserState.Load(StatePath);
            if (state is { IsEmpty: false })
            {
                added = state.AddTo(databasePath);
                log($"Favourites and history brought back after an installation: {added} of {state.Favorites.Count + state.BibleFavorites.Count + state.History.Count}.");
            }

            UserState.MarkReceived(databasePath);
        }

        if (hasPrevious)
        {
            File.Delete(PreviousLibraryPath);
            log("The previous library was removed.");
        }

        return added;
    }

    /// <summary>Favourites and history in a small file beside the church songs.</summary>
    public void SaveState() => UserState.Read(databasePath).Write(StatePath);

    /// <summary>One zip a week. Returns the copy made, or null when none was due.</summary>
    public string? BackupIfDue(DateTime now)
    {
        Directory.CreateDirectory(songs.BackupDirectory);
        var copies = Backups();
        if (copies.Count > 0 && now - File.GetLastWriteTime(copies[0]) < ChurchSongStore.BackupEvery)
        {
            return null;
        }

        SaveState();
        var target = Path.Combine(songs.BackupDirectory, $"messageflow-{now:yyyy-MM-dd-HHmmss}.zip");
        var partial = target + ".part";
        File.Delete(partial);
        var songCopy = Path.Combine(songs.BackupDirectory, "songs.part");
        try
        {
            using (var zip = ZipFile.Open(partial, ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(StatePath, "user-state.json");
                if (Directory.Exists(settingsDirectory))
                {
                    foreach (var file in Directory.GetFiles(settingsDirectory).Where(IsSetting))
                    {
                        zip.CreateEntryFromFile(file, "settings/" + Path.GetFileName(file));
                    }
                }

                if (songs.CopyTo(songCopy))
                {
                    zip.CreateEntryFromFile(songCopy, ChurchSongStore.FileName);
                }
            }
        }
        finally
        {
            File.Delete(songCopy);
        }

        File.Move(partial, target, overwrite: true);
        File.SetLastWriteTime(target, now);
        foreach (var old in Backups().Skip(ChurchSongStore.BackupsKept))
        {
            File.Delete(old);
        }

        return target;
    }

    /// <summary>Newest first (the date is in the name).</summary>
    public IReadOnlyList<string> Backups() =>
        Directory.Exists(songs.BackupDirectory)
            ? Directory.GetFiles(songs.BackupDirectory, "messageflow-*.zip").OrderDescending(StringComparer.Ordinal).ToList()
            : [];

    /// <summary>
    /// Puts a copy back: the settings take the place of today's; favourites, history and songs that are
    /// missing are added, those already here stay as they are.
    /// </summary>
    public (int Lines, int Songs) Restore(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var stateEntry = zip.GetEntry("user-state.json") ?? throw new InvalidDataException(Path.GetFileName(zipPath));
        UserState state;
        using (var stream = stateEntry.Open())
        {
            state = System.Text.Json.JsonSerializer.Deserialize<UserState>(stream) ?? UserState.Empty;
        }

        var lines = state.AddTo(databasePath);
        var songsAdded = 0;
        if (zip.GetEntry(ChurchSongStore.FileName) is { } songEntry)
        {
            var folder = Path.Combine(songs.Directory, "restore.part");
            Directory.CreateDirectory(folder);
            try
            {
                songEntry.ExtractToFile(Path.Combine(folder, ChurchSongStore.FileName), overwrite: true);
                songsAdded = songs.Import(new ChurchSongStore(folder).All()).Added;
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        Directory.CreateDirectory(settingsDirectory);
        foreach (var entry in zip.Entries.Where(entry => entry.FullName == "settings/" + entry.Name && IsSetting(entry.Name)))
        {
            entry.ExtractToFile(Path.Combine(settingsDirectory, entry.Name), overwrite: true);
        }

        return (lines, songsAdded);
    }

    private static bool IsSetting(string path) => !NotCopied.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
}

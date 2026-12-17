using System.Globalization;
using MessageFlow.Core.ChurchSongs;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Data.ChurchSongs;

/// <summary>
/// 1.0.13 F5: the songs the church writes, in their own small database under the Windows user's
/// folder. The library database is replaced at every update and the program folder can be removed:
/// neither touches this file. Nothing here is ever sent anywhere.
/// </summary>
public sealed class ChurchSongStore
{
    public const string FileName = "church_songs.db";
    public const int BackupsKept = 8;
    public static readonly TimeSpan BackupEvery = TimeSpan.FromDays(7);

    private readonly string connectionString;

    public ChurchSongStore(string directory)
    {
        Directory = directory;
        DatabasePath = Path.Combine(directory, FileName);
        connectionString = new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false, DefaultTimeout = 5 }.ToString();
    }

    /// <summary>%LOCALAPPDATA%\MessageFlow\user (checks set MESSAGEFLOW_USER_DIR to leave the church's own songs alone).</summary>
    public static string DefaultDirectory =>
        Environment.GetEnvironmentVariable("MESSAGEFLOW_USER_DIR") is { Length: > 0 } chosen
            ? chosen
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MessageFlow", "user");

    public string Directory { get; }

    public string DatabasePath { get; }

    public string BackupDirectory => Path.Combine(Directory, "backups");

    public IReadOnlyList<ChurchSong> All()
    {
        if (!File.Exists(DatabasePath))
        {
            return [];
        }

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, guid, title, language, musical_key, author, repeat_chorus, slides, updated_at FROM songs ORDER BY title COLLATE NOCASE, id";
        using var reader = command.ExecuteReader();
        var songs = new List<ChurchSong>();
        while (reader.Read())
        {
            songs.Add(new ChurchSong
            {
                Id = reader.GetInt32(0),
                Guid = Guid.Parse(reader.GetString(1)),
                Title = reader.GetString(2),
                Language = reader.GetString(3),
                MusicalKey = reader.GetString(4),
                Author = reader.GetString(5),
                RepeatChorus = reader.GetBoolean(6),
                Slides = ChurchSongFile.SlidesFromJson(reader.GetString(7)),
                UpdatedAt = DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture)
            });
        }

        return songs;
    }

    /// <summary>Adds the song (Id 0) or replaces the one with its Id; returns it as saved.</summary>
    public ChurchSong Save(ChurchSong song)
    {
        using var connection = Open();
        var saved = song with { UpdatedAt = DateTimeOffset.Now };
        using var command = connection.CreateCommand();
        command.CommandText = song.Id == 0
            ? "INSERT INTO songs (guid, title, language, musical_key, author, repeat_chorus, slides, updated_at) VALUES ($guid, $title, $language, $key, $author, $repeat, $slides, $updated); SELECT last_insert_rowid();"
            : "UPDATE songs SET guid=$guid, title=$title, language=$language, musical_key=$key, author=$author, repeat_chorus=$repeat, slides=$slides, updated_at=$updated WHERE id=$id; SELECT CASE changes() WHEN 1 THEN $id ELSE 0 END;";
        command.Parameters.AddWithValue("$id", song.Id);
        command.Parameters.AddWithValue("$guid", saved.Guid.ToString());
        command.Parameters.AddWithValue("$title", saved.Title);
        command.Parameters.AddWithValue("$language", saved.Language);
        command.Parameters.AddWithValue("$key", saved.MusicalKey);
        command.Parameters.AddWithValue("$author", saved.Author);
        command.Parameters.AddWithValue("$repeat", saved.RepeatChorus);
        command.Parameters.AddWithValue("$slides", ChurchSongFile.SlidesToJson(saved.Slides));
        command.Parameters.AddWithValue("$updated", saved.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        var id = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        return id == 0 ? throw new InvalidOperationException("The song is no longer in the church songs.") : saved with { Id = id };
    }

    public void Delete(int id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM songs WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    /// <summary>Adds the songs of a .mfsong file. A song already here word for word is left alone; nothing is ever replaced.</summary>
    public (int Added, int AlreadyHere) Import(IEnumerable<ChurchSong> songs)
    {
        var here = All().ToList();
        int added = 0, already = 0;
        foreach (var song in songs)
        {
            if (here.Any(existing => existing.SameContent(song)))
            {
                already++;
                continue;
            }

            here.Add(Save(song with { Id = 0, Guid = here.Any(existing => existing.Guid == song.Guid) ? Guid.NewGuid() : song.Guid }));
            added++;
        }

        return (added, already);
    }

    /// <summary>One copy a week, the last 8 kept. Returns the copy made, or null when none was due.</summary>
    public string? BackupIfDue(DateTime now)
    {
        if (!File.Exists(DatabasePath))
        {
            return null;
        }

        System.IO.Directory.CreateDirectory(BackupDirectory);
        var copies = Backups();
        if (copies.Count > 0 && now - File.GetLastWriteTime(copies[0]) < BackupEvery)
        {
            return null;
        }

        var target = Path.Combine(BackupDirectory, $"church_songs-{now:yyyy-MM-dd-HHmmss}.db");
        var partial = target + ".part";
        CopyTo(partial);
        File.Move(partial, target, overwrite: true);
        File.SetLastWriteTime(target, now);
        foreach (var old in Backups().Skip(BackupsKept))
        {
            File.Delete(old);
        }

        return target;
    }

    /// <summary>A complete copy of the songs, also while the program is using them. False: there are none.</summary>
    public bool CopyTo(string path)
    {
        if (!File.Exists(DatabasePath))
        {
            return false;
        }

        File.Delete(path);
        using var source = Open();
        using var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        copy.Open();
        source.BackupDatabase(copy);
        return true;
    }

    /// <summary>
    /// Called before the songs are read: a damaged file is put aside (never deleted) and the newest
    /// good copy takes its place. Returns that copy, an empty text when there was none, or null when
    /// nothing was wrong.
    /// </summary>
    public string? RepairIfDamaged(DateTime now)
    {
        if (!File.Exists(DatabasePath) || IsSound(DatabasePath))
        {
            return null;
        }

        File.Move(DatabasePath, Path.Combine(Directory, $"church_songs-damaged-{now:yyyy-MM-dd-HHmmss}.db"));
        File.Delete(DatabasePath + "-journal");
        if (Backups().FirstOrDefault(IsSound) is not { } good)
        {
            return string.Empty;
        }

        File.Copy(good, DatabasePath);
        return good;
    }

    private static bool IsSound(string path)
    {
        try
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false, DefaultTimeout = 5 }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check";
            return command.ExecuteScalar() as string == "ok";
        }
        catch (SqliteException ex)
        {
            return ex.SqliteErrorCode is not (11 or 26); // corrupt, not a database; anything else (busy, read-only) is not damage
        }
    }

    /// <summary>Newest first (the date is in the name).</summary>
    public IReadOnlyList<string> Backups() =>
        System.IO.Directory.Exists(BackupDirectory)
            ? System.IO.Directory.GetFiles(BackupDirectory, "church_songs-*.db").OrderDescending(StringComparer.Ordinal).ToList()
            : [];

    private SqliteConnection Open()
    {
        System.IO.Directory.CreateDirectory(Directory);
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // AUTOINCREMENT: the number of a deleted song is never given to another one.
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS songs (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                guid TEXT NOT NULL,
                title TEXT NOT NULL,
                language TEXT NOT NULL,
                musical_key TEXT NOT NULL,
                author TEXT NOT NULL,
                repeat_chorus INTEGER NOT NULL,
                slides TEXT NOT NULL,
                updated_at TEXT NOT NULL);
            """;
        command.ExecuteNonQuery();
        return connection;
    }
}

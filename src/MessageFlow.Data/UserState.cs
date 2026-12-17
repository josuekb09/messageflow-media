using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Data;

/// <summary>A favourite or projected paragraph, named by what does not change from one library to the next.</summary>
public sealed record SavedParagraph(string Language, string Code, string Title, int Number, string Text, string At, string? Note);

/// <summary>A favourite verse.</summary>
public sealed record SavedVerse(string Translation, int Book, int Chapter, int Verse, string At, string? Note);

/// <summary>
/// 1.0.13 F6: the favourites and the history. They live in the library database, which an update
/// replaces; here they are read out of one library and put into another. Only these three tables are
/// ever written: no sermon, verse or song is touched.
/// </summary>
public sealed record UserState(
    IReadOnlyList<SavedParagraph> Favorites,
    IReadOnlyList<SavedVerse> BibleFavorites,
    IReadOnlyList<SavedParagraph> History)
{
    /// <summary>Marks a library that already received the favourites (SQLite's free "user_version" number).</summary>
    private const int Received = 1013;

    public static readonly UserState Empty = new([], [], []);

    public bool IsEmpty => Favorites.Count + BibleFavorites.Count + History.Count == 0;

    public static UserState Read(string databasePath)
    {
        using var connection = Open(databasePath, SqliteOpenMode.ReadOnly);
        return new UserState(
            ReadParagraphs(connection, "FavoriteParagraphs", "CreatedAt", "Notes"),
            ReadVerses(connection),
            ReadParagraphs(connection, "ProjectionHistories", "ProjectedAt", "SearchQuery"));
    }

    /// <summary>Adds what is missing; nothing already there is changed. Returns how many lines were added.</summary>
    public int AddTo(string databasePath)
    {
        using var connection = Open(databasePath, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        var added = AddParagraphs(connection, Favorites, "FavoriteParagraphs", "CreatedAt", "Notes", oncePerParagraph: true);
        added += AddParagraphs(connection, History, "ProjectionHistories", "ProjectedAt", "SearchQuery", oncePerParagraph: false);
        foreach (var verse in BibleFavorites)
        {
            added += Execute(connection,
                """
                INSERT INTO BibleFavoriteVerses (BibleVerseId, CreatedAt, Notes)
                SELECT v.Id, $at, $note
                FROM BibleVerses v
                JOIN BibleTranslations t ON t.Id = v.TranslationId
                JOIN BibleBooks b ON b.Id = v.BookId
                WHERE t.Abbreviation = $translation AND b.BookOrder = $book AND v.Chapter = $chapter AND v.Verse = $verse
                  AND NOT EXISTS (SELECT 1 FROM BibleFavoriteVerses f WHERE f.BibleVerseId = v.Id)
                LIMIT 1
                """,
                ("$at", verse.At), ("$note", verse.Note), ("$translation", verse.Translation),
                ("$book", verse.Book), ("$chapter", verse.Chapter), ("$verse", verse.Verse));
        }

        transaction.Commit();
        return added;
    }

    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var partial = path + ".part";
        File.WriteAllText(partial, JsonSerializer.Serialize(this));
        File.Move(partial, path, overwrite: true);
    }

    public static UserState? Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<UserState>(File.ReadAllText(path)) : null;

    /// <summary>True until <see cref="MarkReceived"/>: the library was just put there by an installation.</summary>
    public static bool IsNewLibrary(string databasePath)
    {
        using var connection = Open(databasePath, SqliteOpenMode.ReadOnly);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) < Received;
    }

    public static void MarkReceived(string databasePath)
    {
        using var connection = Open(databasePath, SqliteOpenMode.ReadWrite);
        Execute(connection, $"PRAGMA user_version = {Received}");
    }

    private static List<SavedParagraph> ReadParagraphs(SqliteConnection connection, string table, string at, string note)
    {
        var rows = new List<SavedParagraph>();
        if (!HasTable(connection, table))
        {
            return rows;
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            SELECT s.Language, coalesce(s.SermonCode, ''), s.Title, p.ParagraphNumber, p.Text, x.{at}, x.{note}
            FROM {table} x
            JOIN SermonParagraphs p ON p.Id = x.SermonParagraphId
            JOIN Sermons s ON s.Id = p.SermonId
            ORDER BY x.Id
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new SavedParagraph(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.GetString(4),
                reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        return rows;
    }

    private static List<SavedVerse> ReadVerses(SqliteConnection connection)
    {
        var rows = new List<SavedVerse>();
        if (!HasTable(connection, "BibleFavoriteVerses"))
        {
            return rows;
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT t.Abbreviation, b.BookOrder, v.Chapter, v.Verse, f.CreatedAt, f.Notes
            FROM BibleFavoriteVerses f
            JOIN BibleVerses v ON v.Id = f.BibleVerseId
            JOIN BibleTranslations t ON t.Id = v.TranslationId
            JOIN BibleBooks b ON b.Id = v.BookId
            ORDER BY f.Id
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new SavedVerse(
                reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3),
                reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        return rows;
    }

    private static int AddParagraphs(SqliteConnection connection, IReadOnlyList<SavedParagraph> rows, string table, string at, string note, bool oncePerParagraph)
    {
        var added = 0;
        var found = new Dictionary<(string, string, string, int, string), long?>();
        foreach (var row in rows)
        {
            var key = (row.Language, row.Code, row.Title, row.Number, row.Text);
            if (!found.TryGetValue(key, out var id))
            {
                found[key] = id = FindParagraph(connection, row);
            }

            if (id is null)
            {
                continue;
            }

            added += Execute(connection,
                $"""
                INSERT INTO {table} (SermonParagraphId, {at}, {note})
                SELECT $id, $at, $note
                WHERE NOT EXISTS (SELECT 1 FROM {table} WHERE SermonParagraphId = $id{(oncePerParagraph ? "" : $" AND {at} = $at")})
                """,
                ("$id", id), ("$at", row.At), ("$note", row.Note));
        }

        return added;
    }

    /// <summary>
    /// The same words in the same sermon first (paragraphs may have been renumbered), otherwise the
    /// same number in it (the words may have been corrected).
    /// </summary>
    private static long? FindParagraph(SqliteConnection connection, SavedParagraph row)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT p.Id
            FROM Sermons s
            JOIN SermonParagraphs p ON p.SermonId = s.Id
            WHERE s.Language = $language AND coalesce(s.SermonCode, '') = $code AND ($code <> '' OR s.Title = $title)
              AND (p.Text = $text OR p.ParagraphNumber = $number)
            ORDER BY p.Text = $text DESC, s.Title = $title DESC, p.ParagraphNumber = $number DESC, p.Id
            LIMIT 1
            """;
        Bind(command, [("$language", row.Language), ("$code", row.Code), ("$title", row.Title), ("$text", row.Text), ("$number", row.Number)]);
        return command.ExecuteScalar() as long?;
    }

    private static bool HasTable(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", table);
        return (long)command.ExecuteScalar()! > 0;
    }

    private static int Execute(SqliteConnection connection, string sql, params (string Name, object? Value)[] values)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        Bind(command, values);
        return command.ExecuteNonQuery();
    }

    private static void Bind(SqliteCommand command, (string Name, object? Value)[] values)
    {
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            DefaultTimeout = MessageFlowDatabase.LockWaitSeconds
        }.ToString());
        connection.Open();
        return connection;
    }
}

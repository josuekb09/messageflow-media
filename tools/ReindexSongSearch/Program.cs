// Recomputes the search columns of every song (Songs.NormalizedTitle, SongSections.NormalizedText)
// after a change of SongTextNormalizer. Titles and lyrics are only read.
//   ReindexSongSearch <database.db> [--apply]
// Without --apply: lists what would change, the database is opened read-only.
using MessageFlow.Search;
using Microsoft.Data.Sqlite;

if (args.Length == 0)
{
    Console.Error.WriteLine("usage: ReindexSongSearch <database.db> [--apply]");
    return 2;
}

var apply = args.Contains("--apply");
using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
{
    DataSource = args[0],
    Mode = apply ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
    Pooling = false
}.ToString());
connection.Open();
using var transaction = connection.BeginTransaction();

var words = new SortedDictionary<string, int>(StringComparer.Ordinal);
foreach (var (table, source, index) in new[] { ("Songs", "Title", "NormalizedTitle"), ("SongSections", "Text", "NormalizedText") })
{
    var rows = new List<(long Id, string Source, string Index)>();
    using (var read = connection.CreateCommand())
    {
        read.CommandText = $"SELECT Id, {source}, {index} FROM {table}";
        using var reader = read.ExecuteReader();
        while (reader.Read())
        {
            rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        }
    }

    var changed = rows.Select(row => (row.Id, row.Index, New: SongTextNormalizer.Normalize(row.Source)))
        .Where(row => row.New != row.Index)
        .ToList();
    foreach (var row in changed)
    {
        var before = row.Index.Split(' ').ToHashSet();
        var after = row.New.Split(' ').ToHashSet();
        var key = $"{string.Join(' ', before.Except(after))} -> {string.Join(' ', after.Except(before))}";
        words[key] = words.GetValueOrDefault(key) + 1;
        if (apply)
        {
            using var update = connection.CreateCommand();
            update.CommandText = $"UPDATE {table} SET {index} = $value WHERE Id = $id";
            update.Parameters.AddWithValue("$value", row.New);
            update.Parameters.AddWithValue("$id", row.Id);
            update.ExecuteNonQuery();
        }
    }

    Console.WriteLine($"{table}: {rows.Count} rows, {changed.Count} to reindex.");
}

foreach (var (key, count) in words)
{
    Console.WriteLine($"{count,4}  {key}");
}

transaction.Commit();
Console.WriteLine(apply ? "Applied." : "Dry run, nothing written.");
return 0;

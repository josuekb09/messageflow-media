// Imports the Brother Frank books, circular letters and English meetings that the 1.0.14
// inventory found missing (docs/LIBRARY_INVENTORY_1.0.14.md).
//
// The manifest holds the text extracted word for word from the source PDFs, one entry per
// document. Nothing is written without --apply, and a document whose code is already in the
// database is skipped, so the tool can be run again safely.
//
//   dotnet run --project tools/ImportLibrary1014 -- --db <messageflow.db> --manifest <manifest.json> [--apply]

using System.Globalization;
using System.Text.Json;
using MessageFlow.Importer;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;

string Arg(string name) => Array.IndexOf(args, name) is var i && i >= 0 && i + 1 < args.Length
    ? args[i + 1]
    : throw new ArgumentException("Missing " + name);

var apply = args.Contains("--apply");
var documents = JsonDocument.Parse(File.ReadAllText(Arg("--manifest"))).RootElement;

using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
{
    DataSource = Arg("--db"),
    Mode = apply ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly
}.ToString());
connection.Open();

long Scalar(string sql, string? value = null)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    if (value is not null) command.Parameters.AddWithValue("$v", value);
    return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
}

var author = Scalar("SELECT Id FROM Authors WHERE DisplayName = 'Brother Frank'");
var source = Scalar("SELECT Id FROM ContentSources WHERE Name = 'brother_frank'");
var now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
int added = 0, paragraphs = 0;

using var transaction = apply ? connection.BeginTransaction() : null;

long Insert(string sql, params (string Name, object? Value)[] values)
{
    using var command = connection.CreateCommand();
    command.Transaction = transaction;
    command.CommandText = sql + "; SELECT last_insert_rowid();";
    foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    return (long)command.ExecuteScalar()!;
}

foreach (var document in documents.EnumerateArray())
{
    string? Text(string name) => document.GetProperty(name).GetString();
    var code = Text("code")!;
    var lines = document.GetProperty("paragraphs").EnumerateArray().Select(p => (Text: p[0].GetString()!, Page: p[1].GetInt32())).ToList();
    using (var command = connection.CreateCommand())
    {
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM Sermons WHERE SermonCode = $c";
        command.Parameters.AddWithValue("$c", code);
        if ((long)command.ExecuteScalar()! > 0)
        {
            Console.WriteLine($"SKIP  {code}: already in the library");
            continue;
        }
    }

    if (!File.Exists(Text("source"))) throw new FileNotFoundException(code, Text("source"));
    Console.WriteLine($"{(apply ? "ADD " : "WOULD ADD")} {code} | {Text("type")} | {Text("title")} | {lines.Count} paragraphs");
    added++;
    paragraphs += lines.Count;
    if (!apply) continue;

    var sermon = Insert(
        """
        INSERT INTO Sermons (AuthorId, Title, SermonCode, Year, Date, Location, Language, SourceFilePath, CreatedAt, ContentSourceId, ContentType)
        VALUES ($a, $t, $c, $y, $d, $l, 'en', $p, $now, $s, $ct)
        """,
        ("$a", author), ("$t", Text("title")), ("$c", code), ("$y", document.GetProperty("year").GetInt32()),
        ("$d", Text("date") is { } date ? date + " 00:00:00" : null), ("$l", Text("place")), ("$p", Text("source")),
        ("$now", now), ("$s", source), ("$ct", Text("type")));
    for (var i = 0; i < lines.Count; i++)
    {
        Insert(
            "INSERT INTO SermonParagraphs (SermonId, ParagraphNumber, Text, SearchText, PageNumber, CreatedAt) VALUES ($s, $n, $t, $st, $p, $now)",
            ("$s", sermon), ("$n", i + 1), ("$t", lines[i].Text), ("$st", TextCleaner.NormalizeSearchText(lines[i].Text)), ("$p", lines[i].Page), ("$now", now));
    }

    Insert(
        "INSERT INTO ImportLogs (FilePath, Status, Message, ImportedAt) VALUES ($f, 'Imported', $m, $now)",
        ("$f", Text("source")), ("$m", $"Imported {lines.Count} paragraphs (1.0.14 library inventory)."), ("$now", now));
}

transaction?.Commit();
Console.WriteLine($"{(apply ? "APPLIED" : "DRY RUN")}: {added} documents, {paragraphs:N0} paragraphs");

// Every imported document must come first when its title is typed in the app's search box.
if (args.Contains("--check-titles"))
{
    var catalog = await SermonCatalog.GetAsync(connection, CancellationToken.None);
    var missed = 0;
    foreach (var document in documents.EnumerateArray())
    {
        var title = document.GetProperty("title").GetString()!;
        var typed = title.Split(" (")[0];
        var hits = SermonFinder.Find(catalog, typed, "en", author: null, maxResults: 25, filter: _ => true);
        var rank = hits.Select((hit, index) => (hit, index)).FirstOrDefault(pair => pair.hit.Entry.Code == document.GetProperty("code").GetString(), (null!, -1)).index;
        if (rank != 0)
        {
            missed++;
            Console.WriteLine($"rank {rank + 1}: {typed} -> first hit {(hits.Count > 0 ? hits[0].Entry.Title : "none")}");
        }
    }

    Console.WriteLine($"Title search: {documents.GetArrayLength() - missed} of {documents.GetArrayLength()} documents come first.");
}

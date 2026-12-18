// Imports "The Christian Hymnal v4.pdf" (English, 203 songs) into a MessageFlow library.
//
// 1. parse_hymnal.py reads the PDF into pdf-songs.json (number, title, verses and choruses
//    from the line gaps of the PDF; the running "(suite)" header of continuation pages is left out).
// 2. merge_photo_keys.py merges the keys read on the photos of the printed book into keys.json
//    (only keys read with certainty; unsure ones are listed in docs/HYMNAL_REVIEW.md, not imported).
// 3. This tool writes the songs: title "N. TITLE", sections Verse n / Chorus, the chorus after
//    every verse, the key as operator-only metadata. The text is the PDF's, except where
//    book_corrections.json follows the printed book (Josué's decisions in docs/HYMNAL_REVIEW.md).
//    Only songs whose text or key changed are replaced.
//
// It refuses the reference library (database\messageflow.db) unless --allow-reference is given.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MessageFlow.Core.Songs;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

const string SourcePrefix = "christian-hymnal://";
const string SourceFolder = "The Christian Hymnal";
const string FileName = "The Christian Hymnal v4.pdf";

var songsPath = Option("--songs") ?? @"E:\Cache\mf\hymnal\pdf-songs.json";
var keysPath = Option("--keys") ?? @"E:\Cache\mf\hymnal\keys.json";
var databasePath = Option("--database");
var apply = args.Contains("--apply");

var parsed = JsonSerializer.Deserialize<List<ParsedSong>>(File.ReadAllText(songsPath), JsonOptions())!;
ApplyBook(parsed, JsonSerializer.Deserialize<BookCorrections>(
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "book_corrections.json")), JsonOptions())!);
var keys = File.Exists(keysPath)
    ? JsonSerializer.Deserialize<PhotoKeys>(File.ReadAllText(keysPath), JsonOptions())!.Keys
    : new Dictionary<string, string>();

var songs = parsed.Select(song => Build(song, keys.GetValueOrDefault(song.Number.ToString()) ?? string.Empty)).ToList();
var failures = Verify(parsed, songs);
Console.WriteLine($"Songs: {songs.Count}, with chorus: {songs.Count(s => s.Sections.Any(x => x.SectionType == "Chorus"))}, with key: {songs.Count(s => s.MusicalKey.Length > 0)}");
Console.WriteLine($"Numbers: {string.Join(", ", MissingNumbers(parsed))} missing");
foreach (var failure in failures)
{
    Console.WriteLine("FAIL " + failure);
}

if (failures.Count > 0)
{
    return 2;
}

if (!apply || databasePath is null)
{
    Console.WriteLine("Checked. Pass --database <copy of the library> --apply to write.");
    return 0;
}

var reference = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\..\database\messageflow.db"));
if (!args.Contains("--allow-reference") &&
    (string.Equals(Path.GetFullPath(databasePath), Path.GetFullPath(@"E:\My Projects\MessageFlow\database\messageflow.db"), StringComparison.OrdinalIgnoreCase) ||
     string.Equals(Path.GetFullPath(databasePath), reference, StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine("Refused: this is the reference library. Import into a copy, or pass --allow-reference.");
    return 1;
}

await MessageFlowDatabaseRepair.RepairAsync(databasePath, Console.WriteLine);
var options = new DbContextOptionsBuilder<MessageFlowDbContext>()
    .UseSqlite(new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString())
    .Options;
await using (var db = new MessageFlowDbContext(options))
{
    await using var transaction = await db.Database.BeginTransactionAsync();
    var existing = await db.Songs.Where(song => song.SourceFilePath.StartsWith(SourcePrefix)).ToListAsync();
    var unchanged = existing
        .Where(old => songs.Any(song => song.SourceFilePath == old.SourceFilePath && song.ContentHash == old.ContentHash && song.MusicalKey == old.MusicalKey))
        .ToList();
    var replaced = existing.Except(unchanged).ToList();
    var added = songs.Where(song => unchanged.All(old => old.SourceFilePath != song.SourceFilePath)).ToList();
    db.Songs.RemoveRange(replaced);
    await db.SaveChangesAsync();
    db.Songs.AddRange(added);
    await db.SaveChangesAsync();
    await transaction.CommitAsync();
    Console.WriteLine($"Kept {unchanged.Count}, removed {replaced.Count}, imported {added.Count} ({string.Join(", ", added.Select(song => song.Title))}) into {databasePath}.");
}

// Read back what was written and compare with the PDF once more.
await using (var db = new MessageFlowDbContext(options))
{
    var stored = await db.Songs.AsNoTracking().Include(song => song.Sections)
        .Where(song => song.SourceFilePath.StartsWith(SourcePrefix)).ToListAsync();
    var readBack = Verify(parsed, stored);
    Console.WriteLine(readBack.Count == 0 ? $"Read back: {stored.Count} songs identical to the PDF with the book's corrections." : "Read back FAILED");
    readBack.ForEach(failure => Console.WriteLine("FAIL " + failure));
    return readBack.Count == 0 ? 0 : 3;
}

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static void ApplyBook(List<ParsedSong> parsed, BookCorrections book)
{
    foreach (var line in book.Lines)
    {
        var hits = parsed.Single(song => song.Number == line.Number).Stanzas
            .SelectMany(stanza => stanza.Lines.Select((text, index) => (stanza, text, index)))
            .Where(hit => hit.text == line.Pdf)
            .ToList();
        if (hits.Count != 1)
        {
            throw new InvalidOperationException($"{line.Number}: the PDF line to correct was found {hits.Count} times: {line.Pdf}");
        }

        hits[0].stanza.Lines[hits[0].index] = line.Book;
    }

    foreach (var song in book.Songs)
    {
        var target = parsed.Single(candidate => candidate.Number == song.Number);
        target.Stanzas.Clear();
        target.Stanzas.AddRange(song.Stanzas);
    }
}

static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };

static Song Build(ParsedSong parsed, string key)
{
    var sections = new List<SongSection>();
    var chorus = parsed.Stanzas.FirstOrDefault(stanza => stanza.Kind == "chorus");
    var verse = 0;
    for (var i = 0; i < parsed.Stanzas.Count; i++)
    {
        var stanza = parsed.Stanzas[i];
        if (stanza.Kind == "chorus")
        {
            Add("Chorus", "Chorus", stanza.Lines);
            continue;
        }

        Add("Verse", $"Verse {++verse}", stanza.Lines);

        // The chorus is sung after every verse: added where the book does not print it again.
        var next = i + 1 < parsed.Stanzas.Count ? parsed.Stanzas[i + 1] : null;
        if (chorus is not null && next?.Kind != "chorus")
        {
            Add("Chorus", "Chorus", chorus.Lines);
        }
    }

    var title = $"{parsed.Number}. {parsed.Title}";
    return new Song
    {
        Title = title,
        NormalizedTitle = SongTextNormalizer.Normalize(title),
        SourceFilePath = SourcePrefix + parsed.Number,
        SourceFolder = SourceFolder,
        FileName = FileName,
        ImportedAtUtc = DateTime.UtcNow,
        ContentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            title + "\n" + string.Join("\n---\n", sections.Select(section => section.SectionType + "\n" + section.Text))))),
        WarningSummary = string.Empty,
        Language = "en",
        IsActive = true,
        MusicalKey = key,
        Sections = sections
    };

    void Add(string type, string label, IReadOnlyList<string> lines)
    {
        var text = string.Join("\r\n", lines);
        sections.Add(new SongSection
        {
            SectionOrder = sections.Count + 1,
            SectionType = type,
            SectionLabel = label,
            Text = text,
            NormalizedText = SongTextNormalizer.Normalize(text)
        });
    }
}

// Every song keeps the PDF's words exactly: same verses in the same order, every chorus
// identical to the printed one, and a chorus after every verse when the song has one.
static List<string> Verify(IReadOnlyList<ParsedSong> parsed, IReadOnlyList<Song> songs)
{
    var failures = new List<string>();
    if (parsed.Count != 203 || songs.Count != 203)
    {
        failures.Add($"expected 203 songs, found {parsed.Count} parsed / {songs.Count} built");
    }

    var expectedMissing = new[] { 64 }.Concat(Enumerable.Range(113, 18)).ToArray();
    if (!MissingNumbers(parsed).SequenceEqual(expectedMissing))
    {
        failures.Add("missing numbers are not 64 and 113-130");
    }

    foreach (var source in parsed)
    {
        var song = songs.SingleOrDefault(s => s.SourceFilePath == SourcePrefix + source.Number);
        if (song is null)
        {
            failures.Add($"{source.Number}: not built");
            continue;
        }

        var sections = song.Sections.OrderBy(section => section.SectionOrder).ToList();
        var verses = sections.Where(section => section.SectionType == "Verse").Select(section => section.Text).ToList();
        var sourceVerses = source.Stanzas.Where(stanza => stanza.Kind == "verse").Select(stanza => string.Join("\r\n", stanza.Lines)).ToList();
        if (!verses.SequenceEqual(sourceVerses, StringComparer.Ordinal))
        {
            failures.Add($"{source.Number}: verses differ from the PDF");
        }

        var printedChorus = source.Stanzas.FirstOrDefault(stanza => stanza.Kind == "chorus");
        var choruses = sections.Where(section => section.SectionType == "Chorus").Select(section => section.Text).Distinct().ToList();
        if (printedChorus is null ? choruses.Count != 0 : choruses.Count != 1 || choruses[0] != string.Join("\r\n", printedChorus.Lines))
        {
            failures.Add($"{source.Number}: chorus differs from the PDF");
        }

        if (printedChorus is not null)
        {
            for (var i = 0; i < sections.Count; i++)
            {
                if (sections[i].SectionType == "Verse" && (i + 1 >= sections.Count || sections[i + 1].SectionType != "Chorus"))
                {
                    failures.Add($"{source.Number}: no chorus after {sections[i].SectionLabel}");
                }
            }
        }

        if (song.Title != $"{source.Number}. {source.Title}")
        {
            failures.Add($"{source.Number}: title differs");
        }
    }

    return failures;
}

static IEnumerable<int> MissingNumbers(IReadOnlyList<ParsedSong> parsed)
{
    var present = parsed.Select(song => song.Number).ToHashSet();
    return Enumerable.Range(1, parsed.Max(song => song.Number)).Where(number => !present.Contains(number));
}

internal sealed record ParsedSong(int Number, string Title, List<ParsedStanza> Stanzas);

internal sealed record ParsedStanza(string Kind, List<string> Lines);

internal sealed record BookCorrections(List<BookLine> Lines, List<BookSong> Songs);

internal sealed record BookLine(int Number, string Pdf, string Book);

internal sealed record BookSong(int Number, List<ParsedStanza> Stanzas);

internal sealed record PhotoKeys(Dictionary<string, string> Keys);

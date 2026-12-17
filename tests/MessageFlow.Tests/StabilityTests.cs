using System.IO;
using System.IO.Compression;
using MessageFlow.App;
using MessageFlow.App.Services;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Core.Localization;
using MessageFlow.Data;
using MessageFlow.Data.ChurchSongs;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Tests;

/// <summary>1.0.13 F6: startup check, favourites across an update, weekly copies, recovery, keyboard help.</summary>
public sealed class StabilityTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "mf-f6-" + Guid.NewGuid().ToString("N"));

    public StabilityTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>A tiny library; <paramref name="renumbered"/> shifts the paragraphs like a corrected import.</summary>
    private string Library(string name, bool renumbered = false)
    {
        var path = Path.Combine(folder, name);
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        var shift = renumbered ? 1 : 0;
        command.CommandText =
            $"""
            CREATE TABLE Sermons (Id INTEGER PRIMARY KEY, Language TEXT, SermonCode TEXT, Title TEXT);
            CREATE TABLE SermonParagraphs (Id INTEGER PRIMARY KEY, SermonId INTEGER, ParagraphNumber INTEGER, Text TEXT);
            CREATE TABLE FavoriteParagraphs (Id INTEGER PRIMARY KEY AUTOINCREMENT, SermonParagraphId INTEGER NOT NULL, CreatedAt TEXT NOT NULL, Notes TEXT);
            CREATE TABLE ProjectionHistories (Id INTEGER PRIMARY KEY AUTOINCREMENT, SermonParagraphId INTEGER NOT NULL, ProjectedAt TEXT NOT NULL, SearchQuery TEXT);
            CREATE TABLE BibleTranslations (Id INTEGER PRIMARY KEY, Abbreviation TEXT);
            CREATE TABLE BibleBooks (Id INTEGER PRIMARY KEY, BookOrder INTEGER);
            CREATE TABLE BibleVerses (Id INTEGER PRIMARY KEY, TranslationId INTEGER, BookId INTEGER, Chapter INTEGER, Verse INTEGER);
            CREATE TABLE BibleFavoriteVerses (Id INTEGER PRIMARY KEY AUTOINCREMENT, BibleVerseId INTEGER NOT NULL, CreatedAt TEXT NOT NULL, Notes TEXT);
            INSERT INTO Sermons VALUES ({10 + shift}, 'fr', 'FRN63-0318', 'La Première Sceau'), ({20 + shift}, 'en', '65-1127', 'I Have Heard But Now I See');
            INSERT INTO SermonParagraphs VALUES
              ({100 + shift}, {10 + shift}, {1 + shift}, 'Restons debout.'),
              ({101 + shift}, {10 + shift}, {2 + shift}, 'Inclinons la tête.'),
              ({200 + shift}, {20 + shift}, 7, 'Thank you, Brother Neville.');
            INSERT INTO BibleTranslations VALUES ({1 + shift}, 'KJV'), ({2 + shift}, 'LSG');
            INSERT INTO BibleBooks VALUES ({43 + shift}, 43);
            INSERT INTO BibleVerses VALUES ({5000 + shift}, {1 + shift}, {43 + shift}, 3, 16), ({6000 + shift}, {2 + shift}, {43 + shift}, 3, 16);
            """;
        command.ExecuteNonQuery();
        return path;
    }

    private static void Run(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Count(string path, string table)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT count(*) FROM {table}";
        return (long)command.ExecuteScalar()!;
    }

    private static void Favourites(string path) => Run(path,
        """
        INSERT INTO FavoriteParagraphs (SermonParagraphId, CreatedAt, Notes) VALUES (101, '2026-11-01', 'pour dimanche'), (200, '2026-11-02', NULL);
        INSERT INTO ProjectionHistories (SermonParagraphId, ProjectedAt, SearchQuery) VALUES (100, '2026-12-13 10:01', 'restons'), (100, '2026-12-13 10:05', NULL);
        INSERT INTO BibleFavoriteVerses (BibleVerseId, CreatedAt) VALUES (6000, '2026-11-03');
        """);

    [Fact]
    public void Favourites_and_history_follow_the_words_into_a_new_library()
    {
        var old = Library("old.db");
        Favourites(old);
        var updated = Library("new.db", renumbered: true);

        var state = UserState.Read(old);
        Assert.Equal(7, state.AddTo(updated) + 2); // 2 favourites + 2 history + 1 verse = 5
        Assert.Equal(0, state.AddTo(updated)); // a second time adds nothing

        var moved = UserState.Read(updated);
        Assert.Equal(["Inclinons la tête.", "Thank you, Brother Neville."], moved.Favorites.Select(row => row.Text));
        Assert.Equal("pour dimanche", moved.Favorites[0].Note);
        Assert.Equal([3, 7], moved.Favorites.Select(row => row.Number)); // the same words, now paragraph 3
        Assert.Equal(2, moved.History.Count);
        Assert.Equal(new SavedVerse("LSG", 43, 3, 16, "2026-11-03", null), Assert.Single(moved.BibleFavorites));
    }

    [Fact]
    public void A_paragraph_whose_words_were_corrected_is_found_by_its_number()
    {
        var old = Library("old.db");
        Favourites(old);
        var updated = Library("new.db");
        Run(updated, "UPDATE SermonParagraphs SET Text = 'Inclinons la tête un instant.' WHERE Id = 101");

        UserState.Read(old).AddTo(updated);

        Assert.Contains(UserState.Read(updated).Favorites, row => row.Text == "Inclinons la tête un instant." && row.Note == "pour dimanche");
    }

    [Fact]
    public void A_library_receives_the_favourites_once_then_the_previous_one_is_removed()
    {
        var library = Library("messageflow.db");
        var previous = Path.Combine(folder, ChurchBackup.PreviousLibraryName);
        File.Copy(Library("old.db"), previous);
        Favourites(previous);
        var backup = new ChurchBackup(library, Path.Combine(folder, "settings"), new ChurchSongStore(Path.Combine(folder, "user")));
        var log = new List<string>();

        Assert.Equal(5, backup.BringBackAfterInstallation(log.Add));
        Assert.False(File.Exists(previous));
        Assert.False(UserState.IsNewLibrary(library));

        // The operator removes a favourite: the next start must not bring it back from the copy.
        Run(library, "DELETE FROM FavoriteParagraphs");
        backup.SaveState();
        Assert.Equal(0, backup.BringBackAfterInstallation(log.Add));
        Assert.Equal(0, Count(library, "FavoriteParagraphs"));
    }

    [Fact]
    public void A_reinstallation_without_the_old_library_takes_the_favourites_from_the_saved_copy()
    {
        var songs = new ChurchSongStore(Path.Combine(folder, "user"));
        var first = Library("first.db");
        Favourites(first);
        new ChurchBackup(first, Path.Combine(folder, "settings"), songs).SaveState();

        var reinstalled = Library("reinstalled.db");
        Assert.Equal(5, new ChurchBackup(reinstalled, Path.Combine(folder, "settings"), songs).BringBackAfterInstallation(_ => { }));
    }

    [Fact]
    public void The_weekly_copy_holds_settings_favourites_and_songs_and_can_be_put_back()
    {
        var settings = Path.Combine(folder, "settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "ui-language.txt"), "sw");
        File.WriteAllText(Path.Combine(settings, "admin-pin.txt"), "secret");
        File.WriteAllText(Path.Combine(settings, "session.json"), "{}");
        var songs = new ChurchSongStore(Path.Combine(folder, "user"));
        songs.Save(new ChurchSong { Title = "Bwana asifiwe", Language = "sw", Slides = [new(ChurchSlideKind.Verse, "Bwana asifiwe")] });
        var library = Library("messageflow.db");
        Favourites(library);
        var backup = new ChurchBackup(library, settings, songs);
        var monday = new DateTime(2026, 12, 14, 9, 0, 0);

        var copy = backup.BackupIfDue(monday);
        Assert.NotNull(copy);
        Assert.Null(backup.BackupIfDue(monday.AddDays(3)));
        using (var zip = ZipFile.OpenRead(copy))
        {
            Assert.Equal(["church_songs.db", "settings/ui-language.txt", "user-state.json"], zip.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
        }

        for (var week = 1; week <= 9; week++)
        {
            Assert.NotNull(backup.BackupIfDue(monday.AddDays(7 * week)));
        }

        Assert.Equal(ChurchSongStore.BackupsKept, backup.Backups().Count);

        // Everything lost, then the copy is put back.
        Run(library, "DELETE FROM FavoriteParagraphs; DELETE FROM BibleFavoriteVerses;");
        songs.Delete(songs.All()[0].Id);
        File.WriteAllText(Path.Combine(settings, "ui-language.txt"), "en");
        var (lines, songsAdded) = backup.Restore(backup.Backups()[0]);
        Assert.Equal(3, lines);
        Assert.Equal(1, songsAdded);
        Assert.Equal("Bwana asifiwe", songs.All()[0].Title);
        Assert.Equal("sw", File.ReadAllText(Path.Combine(settings, "ui-language.txt")));
        Assert.Equal("secret", File.ReadAllText(Path.Combine(settings, "admin-pin.txt")));
    }

    [Fact]
    public void Damaged_church_songs_come_back_from_the_newest_good_copy()
    {
        var songs = new ChurchSongStore(Path.Combine(folder, "user"));
        songs.Save(new ChurchSong { Title = "Amazing grace", Language = "en", Slides = [new(ChurchSlideKind.Verse, "How sweet the sound")] });
        Assert.Null(songs.RepairIfDamaged(DateTime.Now));
        Assert.NotNull(songs.BackupIfDue(DateTime.Now));
        SqliteConnection.ClearAllPools();
        File.WriteAllBytes(songs.DatabasePath, new byte[8192]); // not a database any more

        var copy = songs.RepairIfDamaged(DateTime.Now);

        Assert.False(string.IsNullOrEmpty(copy));
        Assert.Equal("Amazing grace", Assert.Single(songs.All()).Title);
        Assert.Single(Directory.GetFiles(songs.Directory, "church_songs-damaged-*.db"));
    }

    [Fact]
    public void The_startup_check_finds_a_library_cut_short_or_not_a_database()
    {
        var good = Library("good.db");
        Assert.Null(LibraryCheck.FindDamage(good));

        var cut = Path.Combine(folder, "cut.db");
        var bytes = File.ReadAllBytes(good);
        File.WriteAllBytes(cut, bytes[..(bytes.Length - 4096)]);
        Assert.Contains("cut short", LibraryCheck.FindDamage(cut));

        var text = Path.Combine(folder, "text.db");
        File.WriteAllText(text, "this is not a library");
        Assert.NotNull(LibraryCheck.FindDamage(text));

        var empty = Path.Combine(folder, "empty.db");
        Run(empty, "CREATE TABLE Other (Id INTEGER)");
        Assert.NotNull(LibraryCheck.FindDamage(empty));
    }

    [Fact]
    public void The_place_of_the_operator_is_written_read_and_cleared()
    {
        var path = Path.Combine(folder, "session.json");
        var entry = new ProjectedTodayEntry { Kind = MessageFlow.App.ViewModels.ProjectionContentType.Sermon, SourceId = 12, ItemId = 345, Label = "La Semence §45" };
        SessionState.Write(new SessionState("SermonsTab", entry).ToJson(), path);

        var read = SessionState.Load(path);
        Assert.Equal("SermonsTab", read!.Tab);
        Assert.Equal(345, read.Open!.ItemId);
        Assert.Equal("La Semence §45", read.Open.Label);

        SessionState.Clear(path);
        Assert.Null(SessionState.Load(path));
    }

    [Fact]
    public void The_installer_puts_the_old_library_aside_for_the_favourites()
    {
        var script = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), "messageflow.iss"));
        Assert.Contains("RenameFile(LibraryPath, PreviousLibraryPath)", script);
        Assert.Contains(ChurchBackup.PreviousLibraryName, script);
        Assert.Contains("procedure DeinitializeSetup", script);
    }

    [Fact]
    public void Nothing_in_the_program_asks_the_internet_for_an_update()
    {
        // F6: "never show an update prompt while something is projected": MessageFlow never asks at all.
        var app = Path.Combine(NoHardCodedStringsTests.Root(), "src");
        var calls = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(file => File.ReadAllText(file) is var text && (text.Contains("HttpClient") || text.Contains("WebClient") || text.Contains("WebRequest")))
            .ToList();
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    [InlineData("sw")]
    public void The_keyboard_help_is_written_in_every_language(string language)
    {
        var values = language switch { "fr" => UiStringsFrench.Values, "sw" => UiStringsSwahili.Values, _ => UiStringsEnglish.Values };
        var keys = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\KeyboardHelpWindow.xaml.cs"));
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(keys, @"Loc\.T\(""(?<key>Help_[A-Za-z]+)""\)"))
        {
            Assert.True(values.ContainsKey(match.Groups["key"].Value), match.Groups["key"].Value);
        }

        Assert.DoesNotContain(values["Help_Title"], language == "en" ? [] : new[] { UiStringsEnglish.Values["Help_Title"] });
    }
}

using System.IO;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Songs;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Tests;

/// <summary>1.0.13 phase 8: The Christian Hymnal, its number search and its operator-only key.</summary>
public sealed class ChristianHymnalTests
{
    [Fact]
    public async Task RepairAddsAnEmptyKeyToExistingSongsWithoutTouchingThem()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mf-hymnal-{Guid.NewGuid():N}.db");
        try
        {
            // A library from before 1.0.13: the full schema, without the key column.
            var options = new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new MessageFlowDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
            }

            await using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                await connection.OpenAsync();
                var command = connection.CreateCommand();
                command.CommandText = """
                    ALTER TABLE "Songs" DROP COLUMN "MusicalKey";
                    INSERT INTO "Songs" ("Title","NormalizedTitle","SourceFilePath","SourceFolder","FileName","ImportedAtUtc","ContentHash","WarningSummary","Language","IsActive")
                    VALUES ('10. IT MAY BE AT MORN','10 IT MAY BE AT MORN','old://10','Songs','10.pptx','2026-01-01','h','','en',1);
                    """;
                await command.ExecuteNonQueryAsync();
            }

            await MessageFlowDatabaseRepair.RepairAsync(path);

            await using var check = new SqliteConnection($"Data Source={path};Pooling=False");
            await check.OpenAsync();
            var read = check.CreateCommand();
            read.CommandText = """SELECT "Title", "MusicalKey" FROM "Songs" """;
            await using var reader = await read.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("10. IT MAY BE AT MORN", reader.GetString(0));
            Assert.Equal(string.Empty, reader.GetString(1));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ANumberFindsThatHymnFirstAndTheResultCarriesItsKey()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mf-hymnal-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using (var db = new MessageFlowDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                db.Songs.AddRange(
                    Song("250. A LATER HYMN", "Glory to His name", string.Empty),
                    Song("7. SEVEN", "We sing 25 times a day", "G"),
                    Song("25. I SURRENDER ALL", "All to Jesus I surrender", "Eb"));
                await db.SaveChangesAsync();
            }

            await using (var db = new MessageFlowDbContext(options))
            {
                var results = await new SongSearchService(db).SearchAsync(new SongSearchQuery("25", Language: "en"));
                Assert.Equal("25. I SURRENDER ALL", results[0].Title);
                Assert.Equal("Eb", results[0].MusicalKey);

                var byLyrics = await new SongSearchService(db).SearchAsync(new SongSearchQuery("jesus i surrender", Language: "en"));
                Assert.Equal("25. I SURRENDER ALL", Assert.Single(byLyrics).Title);

                var byTitle = await new SongSearchService(db).SearchAsync(new SongSearchQuery("surrender all", Language: "en"));
                Assert.Equal("25. I SURRENDER ALL", Assert.Single(byTitle).Title);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }

        static Song Song(string title, string lyrics, string key) => new()
        {
            Title = title,
            NormalizedTitle = SongTextNormalizer.Normalize(title),
            SourceFilePath = "christian-hymnal://" + title,
            SourceFolder = "The Christian Hymnal",
            FileName = "The Christian Hymnal v4.pdf",
            ImportedAtUtc = DateTime.UtcNow,
            ContentHash = title,
            Language = "en",
            MusicalKey = key,
            Sections = [new SongSection { SectionOrder = 1, SectionType = "Verse", SectionLabel = "Verse 1", Text = lyrics, NormalizedText = SongTextNormalizer.Normalize(lyrics) }]
        };
    }

    [Fact]
    public void TheKeyIsShownToTheOperatorOnly()
    {
        var withKey = new SongResultViewModel(new SongSearchResult(1, 2, "25. I SURRENDER ALL", "The Christian Hymnal", "f.pdf", "christian-hymnal://25", string.Empty, "Verse 1", "All to Jesus", "Eb"));
        Assert.Contains("Eb", withKey.MetaLine);
        Assert.Contains("The Christian Hymnal", withKey.MetaLine);

        var withoutKey = new SongResultViewModel(new SongSearchResult(1, 2, "1. HERE IS LOVE", "Songs", "f.pptx", "p", string.Empty, "Slide 1", "text"));
        Assert.False(withoutKey.HasMusicalKey);
        Assert.Equal("Songs | Slide 1", withoutKey.MetaLine);

        // Nothing on the projection side reads the key: only the operator's result card, preview line and the import.
        var src = Path.Combine(RepositoryRoot(), "src");
        var readers = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && File.ReadAllText(file).Contains("MusicalKey"))
            .Select(Path.GetFileName)
            .Where(name => !name!.Contains("ChurchSong", StringComparison.Ordinal)) // the editor of the church's own songs (1.0.13 F5)
            .Order()
            .ToList();
        Assert.Equal(
            ["MainViewModel.cs", "MessageFlowDatabaseRepair.cs", "MessageFlowDbContext.cs", "Song.cs", "SongResultViewModel.cs", "SongSearchResult.cs", "SongSearchService.cs"],
            readers);
        Assert.DoesNotContain("MusicalKey", File.ReadAllText(Path.Combine(src, "MessageFlow.App", "ProjectWindow.xaml")));
    }

    private static string RepositoryRoot() => NoHardCodedStringsTests.Root();
}

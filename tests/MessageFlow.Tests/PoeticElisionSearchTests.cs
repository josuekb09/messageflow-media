using System.IO;
using MessageFlow.Core.Songs;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Tests;

/// <summary>1.0.13: "suffering" finds "suff'ring" in the songs; the lyrics themselves never change.</summary>
public sealed class PoeticElisionSearchTests
{
    [Theory]
    [InlineData("suff'ring", "suffering")]
    [InlineData("suff’ring", "suffering")]
    [InlineData("o'er", "over")]
    [InlineData("o'ershadowed", "overshadowed")]
    [InlineData("ev'ry", "every")]
    [InlineData("heav'n", "heaven")]
    [InlineData("heav'nly", "heavenly")]
    [InlineData("num'rous", "numerous")]
    [InlineData("wand'rings", "wanderings")]
    [InlineData("list'ning", "listening")]
    [InlineData("pow'r", "power")]
    [InlineData("deliv'rer", "deliverer")]
    [InlineData("vict'ry", "victory")]
    [InlineData("calv'ry's", "calvary's")]
    [InlineData("conq'ror", "conqueror")]
    [InlineData("conqu'ring", "conquering")]
    [InlineData("pris'ner", "prisoner")]
    [InlineData("sorr'wing", "sorrowing")]
    [InlineData("ne'er", "never")]
    [InlineData("e'er", "ever")]
    [InlineData("e'en", "even")]
    [InlineData("whate'er", "whatever")]
    [InlineData("wher'er", "wherever")]
    [InlineData("lov'st", "lovest")]
    [InlineData("would'st", "wouldst")]
    [InlineData("ransom'd", "ransomed")]
    [InlineData("bro't", "brought")]
    [InlineData("th'eternal", "the eternal")]
    public void AnElidedWordIsIndexedAsTheFullWord(string elided, string full)
    {
        Assert.Equal(SongTextNormalizer.Normalize(full), SongTextNormalizer.Normalize(elided));
    }

    [Theory]
    [InlineData("God's", "GOD S")]
    [InlineData("Father's", "FATHER S")]
    [InlineData("they're", "THEY RE")]
    [InlineData("we're", "WE RE")]
    [InlineData("they'll", "THEY LL")]
    [InlineData("they'd", "THEY D")]
    [InlineData("I'd", "I D")]
    [InlineData("don't", "DON T")]
    [InlineData("I'm", "I M")]
    [InlineData("l'Eternel", "L ETERNEL")]
    [InlineData("d'or", "D OR")]
    [InlineData("qu'on", "QU ON")]
    [InlineData("n'rien", "N RIEN")]
    [InlineData("aujourd'hui", "AUJOURD HUI")]
    [InlineData("pa'li", "PA LI")]
    [InlineData("na'pata", "NA PATA")]
    [InlineData("wakinung'unika", "WAKINUNG UNIKA")]
    public void PossessivesContractionsFrenchAndSwahiliStayAsTheyWere(string word, string expected)
    {
        Assert.Equal(expected, SongTextNormalizer.Normalize(word));
    }

    [Fact]
    public async Task InTheRealLibraryEmblemOfSufferingFindsHymn167First()
    {
        if (TestLibrary.Find() is not { } library)
        {
            return;
        }

        var options = new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite($"Data Source={library};Mode=ReadOnly;Pooling=False").Options;
        await using var db = new MessageFlowDbContext(options);
        foreach (var language in new[] { "en", null })
        {
            var results = await new SongSearchService(db).SearchAsync(new SongSearchQuery("emblem of suffering", Language: language));
            Assert.Equal("167. THE OLD RUGGED CROSS", results[0].Title);
            Assert.Contains("suff'ring", results[0].LyricSnippet);
        }

        // The index of the library follows the normalisation in use.
        foreach (var section in await db.Songs.AsNoTracking().SelectMany(song => song.Sections).Select(section => new { section.Id, section.Text, section.NormalizedText }).ToListAsync())
        {
            Assert.True(SongTextNormalizer.Normalize(section.Text) == section.NormalizedText, $"Section {section.Id} is not reindexed: run tools/ReindexSongSearch.");
        }
    }

    [Fact]
    public async Task TheFullWordAndThePrintedWordBothFindTheSongAndItsTextIsUnchanged()
    {
        const string cross = "On a hill far away stood an old rugged cross,\r\nThe emblem of suff'ring and shame,";
        var path = Path.Combine(Path.GetTempPath(), $"mf-elision-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            await using var db = new MessageFlowDbContext(options);
            await db.Database.EnsureCreatedAsync();
            db.Songs.AddRange(
                Song("167. THE OLD RUGGED CROSS", cross),
                Song("2. NUMBERLESS", "The scenes are too num'rous to tell, O'er ev'ry hill to heav'n from my wand'rings"));
            await db.SaveChangesAsync();
            var search = new SongSearchService(db);

            // Also as it is being typed.
            foreach (var query in new[] { "emblem of suffering", "emblem of suff'ring", "emblem of suff’ring", "emblem of suff'r", "EMBLEM OF SUFFER" })
            {
                var result = Assert.Single(await search.SearchAsync(new SongSearchQuery(query, Language: "en")));
                Assert.Equal("167. THE OLD RUGGED CROSS", result.Title);
                Assert.Equal(cross, result.LyricSnippet);
            }

            foreach (var query in new[] { "too numerous to tell", "over every hill", "o'er ev'ry hill", "to heaven", "my wanderings" })
            {
                Assert.Equal("2. NUMBERLESS", Assert.Single(await search.SearchAsync(new SongSearchQuery(query, Language: "en"))).Title);
            }

            Assert.Equal(cross, (await db.Songs.Include(song => song.Sections).FirstAsync()).Sections.Single().Text);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }

        static Song Song(string title, string lyrics) => new()
        {
            Title = title,
            NormalizedTitle = SongTextNormalizer.Normalize(title),
            SourceFilePath = "test://" + title,
            SourceFolder = "Songs",
            FileName = "f.pdf",
            ImportedAtUtc = DateTime.UtcNow,
            ContentHash = title,
            Language = "en",
            Sections = [new SongSection { SectionOrder = 1, SectionType = "Verse", SectionLabel = "Verse 1", Text = lyrics, NormalizedText = SongTextNormalizer.Normalize(lyrics) }]
        };
    }
}

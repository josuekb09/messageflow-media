using System.Diagnostics;
using System.IO;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Tests;

/// <summary>
/// Operator feedback on 1.0.11: "finding a sermon (Brother Branham or Brother Frank) is hard".
/// These checks hold the sermon finder to how an operator remembers a sermon: part of the title
/// (misspelt, without accents or apostrophes), the date in any form, the code, or the place.
/// </summary>
// 1.0.13: the timed library tests run one after the other, not beside each other.
[Collection("Library timing")]
public sealed class SermonFinderTests
{
    private static readonly SermonCatalogEntry[] Catalog =
    [
        new(1, "Jezebel Religion VGR", "61-0319", 1961, new DateTime(1961, 3, 19), null, "en", "branham", 1),
        new(2, "Painted Face Jezebel VGR", "56-1003", 1956, new DateTime(1956, 10, 3), null, "en", "branham", 1),
        new(3, "The Seventh Seal VGR", "63-0324E", 1963, new DateTime(1963, 3, 24), null, "en", "branham", 1),
        new(4, "The First Seal VGR", "63-0318", 1963, new DateTime(1963, 3, 18), null, "en", "branham", 1),
        new(5, "Gods Only Provided Place Of Worship VGR", "65-1128M", 1965, new DateTime(1965, 11, 28), null, "en", "branham", 1),
        new(6, "On The Wings Of A Snow White Dove VGR", "65-1128E", 1965, new DateTime(1965, 11, 28), null, "en", "branham", 1),
        new(7, "Le Septième Sceau", "FRN63-0324E", 1963, new DateTime(1963, 3, 24), null, "fr", "branham", 2),
        new(8, "Le Premier Sceau", "FRN63-0318", 1963, new DateTime(1963, 3, 18), null, "fr", "branham", 2),
        new(9, "Le Seul Lieu D'adoration que Dieu Adonné", "FRN65-1128M", 1965, new DateTime(1965, 11, 28), null, "fr", "branham", 2),
        new(10, "La brèche entre les sept âges de l'Église et les sept Sceaux", "FRN63-0317E", 1963, new DateTime(1963, 3, 17), null, "fr", "branham", 2),
        new(11, "Muhuri wa Sita", "SWA63-0323", 1963, new DateTime(1963, 3, 23), null, "sw", "branham", 3),
        new(12, "Muhuri wa Saba", "SWA63-0324E", 1963, new DateTime(1963, 3, 24), null, "sw", "branham", 3),
        new(13, "Mahali Pekee Palipowekwa na Mungu Pa Kuabudia", "SWA65-1128M", 1965, new DateTime(1965, 11, 28), null, "sw", "branham", 3),
        new(14, "L’accomplissement des prophéties bibliques dans notre temps (2019-06-01, Krefeld)", "EF-2019-06-01-KREFELD-REUN-FR088", 2019, new DateTime(2019, 6, 1), "Krefeld", "fr", "frank", 4),
        new(15, "L'ouverture des sept Sceaux (2023-03-26, Zürich)", "EF-2023-03-26-ZURICH-REUN-FR155", 2023, new DateTime(2023, 3, 26), "Zürich", "fr", "frank", 4),
        new(16, "Réunion Mensuelle de Krefeld «Classification Biblique du Sermon de Frère William Marrion Branham: Introduction Aux Sept Sceaux!» (1989-10-15, Krefeld)", "EF-1989-10-15-KREFELD-RETR-BR-FR436", 1989, new DateTime(1989, 10, 15), "Krefeld", "fr", "frank", 4),
        new(17, "On the true love of God! (1 Corinthians 13:1–13) (1991-05-26, Zürich)", "EF-1991-05-26-ZURICH-RETR-EN028", 1991, new DateTime(1991, 5, 26), "Zürich", "en", "frank", 5),
    ];

    private static int Top(string query, string? language, string? author = null) =>
        SermonFinder.Find(Catalog, query, language, author).First().Entry.SermonId;

    private static int[] Ids(string query, string? language, string? author = null) =>
        SermonFinder.Find(Catalog, query, language, author).Select(match => match.Entry.SermonId).ToArray();

    [Theory]
    [InlineData("jezebel religion", "en", 1)]
    [InlineData("jezabel religon", "en", 1)]          // two slips
    [InlineData("religion jezebel", "en", 1)]         // any order
    [InlineData("seventh seal", "en", 3)]
    [InlineData("sevnth seal", "en", 3)]
    [InlineData("snow white dove", "en", 6)]
    [InlineData("le septieme sceau", "fr", 7)]        // no accents
    [InlineData("septième sceau", "fr", 7)]
    [InlineData("seul lieu d'adoration", "fr", 9)]
    [InlineData("seul lieu d’adoration", "fr", 9)]    // typographic apostrophe
    [InlineData("seul lieu dadoration", "fr", 9)]     // apostrophe left out
    [InlineData("breche sept ages eglise", "fr", 10)]
    [InlineData("muhuri wa sita", "sw", 11)]
    [InlineData("muhri wa sita", "sw", 11)]
    [InlineData("pekee kuabudia", "sw", 13)]
    [InlineData("l'accomplissement des propheties", "fr", 14)]
    [InlineData("« Classification Biblique »", "fr", 16)]
    [InlineData("classification biblique", "fr", 16)]
    public void Title_words_find_the_sermon_first(string query, string language, int expected)
    {
        Assert.Equal(expected, Top(query, language));
    }

    [Theory]
    [InlineData("63-0324E", "en", 3)]
    [InlineData("63-0324e", "en", 3)]
    [InlineData("FRN63-0324E", "fr", 7)]
    [InlineData("63-0324E", "fr", 7)]      // the English code finds the French copy
    [InlineData("SWA63-0323", "sw", 11)]
    [InlineData("63 0323", "sw", 11)]
    public void A_code_finds_the_sermon_first(string query, string language, int expected)
    {
        Assert.Equal(expected, Top(query, language));
    }

    [Theory]
    [InlineData("651128")]
    [InlineData("65-1128")]
    [InlineData("1965-11-28")]
    [InlineData("28/11/1965")]
    [InlineData("28.11.1965")]
    [InlineData("November 28, 1965")]
    [InlineData("28 November 1965")]
    public void A_date_in_any_form_finds_both_services_of_that_day(string query)
    {
        Assert.Equal([5, 6], Ids(query, "en").Order().ToArray());
    }

    [Theory]
    [InlineData("28 novembre 1965", "fr", 9)]
    [InlineData("28 Novemba 1965", "sw", 13)]
    public void Month_names_are_understood_in_french_and_swahili(string query, string language, int expected)
    {
        Assert.Equal([expected], Ids(query, language));
    }

    [Fact]
    public void A_place_and_a_year_find_brother_franks_meeting()
    {
        Assert.Equal(14, Top("krefeld 2019", "fr"));
        Assert.Equal(15, Top("zurich sceaux", "fr"));
        Assert.Equal(17, Top("zurich 1991", "en"));
    }

    [Fact]
    public void Words_with_a_year_keep_only_that_year()
    {
        Assert.Equal([1], Ids("jezebel 1961", "en"));
    }

    [Fact]
    public void French_search_returns_french_content_only_unless_all_languages()
    {
        Assert.All(SermonFinder.Find(Catalog, "sceau", "fr"), match => Assert.Equal("fr", match.Entry.Language));
        Assert.All(SermonFinder.Find(Catalog, "seal", "fr"), match => Assert.Equal("fr", match.Entry.Language));
        Assert.Empty(SermonFinder.Find(Catalog, "seventh seal", "fr"));

        var everywhere = SermonFinder.Find(Catalog, "65-1128", language: null).Select(match => match.Entry.Language).Distinct().Order();
        Assert.Equal(["en", "fr", "sw"], everywhere);
    }

    [Fact]
    public void Author_scope_and_author_words_narrow_the_search()
    {
        Assert.All(SermonFinder.Find(Catalog, "sceaux", "fr", author: "frank"), match => Assert.Equal("frank", match.Entry.Author));
        Assert.All(SermonFinder.Find(Catalog, "sceaux", "fr", author: "branham"), match => Assert.Equal("branham", match.Entry.Author));
        Assert.All(SermonFinder.Find(Catalog, "frank sceaux", "fr"), match => Assert.Equal("frank", match.Entry.Author));
    }

    [Fact]
    public void Nonsense_finds_nothing()
    {
        Assert.Empty(SermonFinder.Find(Catalog, "xqzv wplk", "en"));
        Assert.Empty(SermonFinder.Find(Catalog, "   ", "en"));
        Assert.Empty(SermonFinder.Find(Catalog, "31/02/1965", "en"));
    }

    // Real phrases an operator types, checked against the real library (read only).
    public static TheoryData<string, string, string?, string> RealQueries => new()
    {
        { "jezabel religon", "en", null, "61-0319" },
        { "seventh seal", "en", null, "63-0324E" },
        { "the first seal", "en", null, "63-0318" },
        { "65-1128M", "en", null, "65-1128M" },
        { "snow white dove", "en", null, "65-1128E" },
        { "le septieme sceau", "fr", null, "FRN63-0324E" },
        { "Le Premier Sceau", "fr", null, "FRN63-0318" },
        { "seul lieu dadoration", "fr", null, "FRN65-1128M" },
        { "muhuri wa sita", "sw", null, "SWA63-0323" },
        { "muhri wa kwanza", "sw", null, "SWA63-0318" },
        { "pekee kuabudia", "sw", null, "SWA65-1128M" },
        { "ouverture des sept sceaux", "fr", "frank", "EF-2023-03-26-ZURICH-REUN-FR155" },
        { "true love of God 1991", "en", "frank", "EF-1991-05-26-ZURICH-RETR-EN028" },
    };

    [Theory]
    [MemberData(nameof(RealQueries))]
    public async Task Real_library_finds_the_expected_sermon_in_the_top_three(string query, string language, string? author, string expectedCode)
    {
        var library = TestLibrary.Find();
        if (library is null)
        {
            return;
        }

        var catalog = await RealCatalog.Value;

        // The first search of a session also prepares the word lists of every title (once).
        var first = Stopwatch.StartNew();
        SermonFinder.Find(catalog, "warm up", language);
        first.Stop();
        Assert.True(first.ElapsedMilliseconds < 1000, $"first search took {first.ElapsedMilliseconds} ms");

        // Best of three: the whole suite runs other tests on the same CPU at the same time.
        var codes = new List<string>();
        var best = long.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            codes = SermonFinder.Find(catalog, query, language, author, 3).Select(match => match.Entry.Code).ToList();
            watch.Stop();
            best = Math.Min(best, watch.ElapsedMilliseconds);
        }

        Assert.Contains(expectedCode, codes);
        Assert.True(best < 100, $"'{query}' took {best} ms");
    }

    private static readonly Lazy<Task<IReadOnlyList<SermonCatalogEntry>>> RealCatalog = new(async () =>
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = TestLibrary.Find()!, Mode = SqliteOpenMode.ReadOnly }.ToString());
        return await SermonCatalog.LoadAsync(connection);
    });

    [Fact]
    public async Task Real_catalog_loads_quickly()
    {
        var library = TestLibrary.Find();
        if (library is null)
        {
            return;
        }

        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = library, Mode = SqliteOpenMode.ReadOnly }.ToString());
        var watch = Stopwatch.StartNew();
        var catalog = await SermonCatalog.LoadAsync(connection);
        watch.Stop();

        Assert.True(catalog.Count > 3000, $"only {catalog.Count} documents");
        Assert.True(watch.ElapsedMilliseconds < 1000, $"catalog took {watch.ElapsedMilliseconds} ms");
        File.AppendAllText(Path.Combine(Path.GetTempPath(), "mf-timings.txt"), $"catalog-load {watch.ElapsedMilliseconds} ms, {catalog.Count} documents{Environment.NewLine}");
    }
}

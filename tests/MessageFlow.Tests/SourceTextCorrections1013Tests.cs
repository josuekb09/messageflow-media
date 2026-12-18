using MessageFlow.App.ViewModels;
using MessageFlow.Core.Sermons;
using MessageFlow.Importer;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.13 phase 1b: the stored text now carries the characters printed in the PDFs (’ “ ” — … and
/// the French narrow no-break space). Search must still find them when the operator types the plain
/// keyboard characters, and a document waiting for review is never listed.
/// </summary>
public sealed class SourceTextCorrections1013Tests
{
    private const char NarrowNbsp = (char)0x202F;

    [Theory]
    [InlineData("l’homme a dit : “Seigneur…” — oui", "l'homme a dit: \"Seigneur...\" - oui")]
    [InlineData("That’s good.", "That's good.")]
    [InlineData("‘THUS SAITH THE LORD.’", "'THUS SAITH THE LORD.'")]
    [InlineData("Hébreux 13:8", "Hébreux 13: 8")]
    public void The_search_column_is_the_same_for_printed_and_typed_characters(string printed, string typed)
    {
        Assert.Equal(TextCleaner.NormalizeSearchText(typed), TextCleaner.NormalizeSearchText(printed));
    }

    [Fact]
    public void The_french_narrow_space_is_not_part_of_the_search_column()
    {
        Assert.Equal(
            TextCleaner.NormalizeSearchText("Il a dit: Ô Dieu!"),
            TextCleaner.NormalizeSearchText($"Il a dit{NarrowNbsp}: Ô Dieu{NarrowNbsp}!"));
    }

    [Theory]
    [InlineData("l’homme", "l'homme")]
    [InlineData("“Seigneur”", "\"Seigneur\"")]
    [InlineData("vous—vous", "vous-vous")]
    public void A_typed_query_matches_the_printed_text(string printed, string typed)
    {
        Assert.Equal(
            SermonTextSearchPattern.NormalizeForSearch(typed),
            SermonTextSearchPattern.NormalizeForSearch(printed));
    }

    [Fact]
    public void The_printed_narrow_space_before_a_colon_is_kept_on_screen()
    {
        var shown = ParagraphDisplayTextCleaner.Clean($"Jésus a dit{NarrowNbsp}: “Je suis.”");

        Assert.Contains($"dit{NarrowNbsp}:", shown);
        Assert.Contains("“Je suis.”", shown);
    }

    [Fact]
    public async Task A_document_waiting_for_review_is_not_in_the_catalog()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var create = connection.CreateCommand())
        {
            create.CommandText =
                $"""
                CREATE TABLE Authors (Id INTEGER PRIMARY KEY, DisplayName TEXT);
                CREATE TABLE Sermons (Id INTEGER PRIMARY KEY, Title TEXT, SermonCode TEXT, Year INTEGER, Date TEXT,
                    Location TEXT, Language TEXT, AuthorId INTEGER, ContentSourceId INTEGER, ContentType TEXT);
                INSERT INTO Authors VALUES (3, 'Brother Frank');
                INSERT INTO Sermons VALUES (1, 'Circular Letter April 2009', 'CL-2009-04', 2009, NULL, NULL, 'en', 3, 5, '{Sermon.NeedsReviewContentType}');
                INSERT INTO Sermons VALUES (2, 'Circular Letter December 2009', 'CL-2009-12', 2009, NULL, NULL, 'en', 3, 5, NULL);
                INSERT INTO Sermons VALUES (3, 'Circular Letter June 1980', 'CL-1980-06', 1980, NULL, NULL, 'en', 3, 5, 'CircularLetter');
                """;
            await create.ExecuteNonQueryAsync();
        }

        var catalog = await SermonCatalog.LoadAsync(connection);

        Assert.Equal([2, 3], catalog.Select(entry => entry.SermonId).OrderBy(id => id).ToArray());
    }
}

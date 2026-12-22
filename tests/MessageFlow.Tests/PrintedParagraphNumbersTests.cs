using System.IO;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Localization;
using MessageFlow.Core.Sermons;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.14: the operator reads and types the paragraph number printed in the PDF. Ids, order and
/// texts are not touched; a number printed twice offers both places; nothing is guessed.
/// </summary>
[Collection("Library timing")]
public sealed class PrintedParagraphNumbersTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("mf-printed-").FullName;
    private readonly string database;
    private readonly Dictionary<int, int> ids = [];

    public PrintedParagraphNumbersTests()
    {
        database = Path.Combine(folder, "library.db");
        using var context = Context();
        context.Database.EnsureCreated();
        var author = new Author { FullName = "Test Author", DisplayName = "Test Author" };
        var shifted = new Sermon { Author = author, Title = "Two Parts", SermonCode = "TST1", Year = 1962, Language = "en", SourceFilePath = "a.pdf" };
        var plain = new Sermon { Author = author, Title = "One Part", SermonCode = "TST2", Year = 1963, Language = "en", SourceFilePath = "b.pdf" };
        for (var number = 1; number <= 7; number++)
        {
            shifted.Paragraphs.Add(new SermonParagraph { ParagraphNumber = number, Text = $"Shifted words {number}.", SearchText = $"SHIFTED WORDS {number}", PageNumber = number });
            plain.Paragraphs.Add(new SermonParagraph { ParagraphNumber = number, Text = $"Plain words {number}.", SearchText = $"PLAIN WORDS {number}", PageNumber = number });
        }

        context.Sermons.AddRange(shifted, plain);
        context.SaveChanges();
        foreach (var paragraph in shifted.Paragraphs)
        {
            ids[paragraph.ParagraphNumber] = paragraph.Id;
        }

        // Stored 1..7 = printed: none, 2, 2 (continued), 3 and 4 together, 5, then part two: 2, 3.
        using var connection = new SqliteConnection($"Data Source={database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = PrintedParagraphNumbers.CreateTableSql +
            $"INSERT INTO PrintedParagraphNumbers VALUES ({ids[1]},0,NULL,0),({ids[2]},0,2,0),({ids[3]},0,2,1),({ids[4]},0,3,0),({ids[4]},1,4,0),({ids[5]},0,5,0),({ids[6]},0,2,0),({ids[7]},0,3,0)";
        command.ExecuteNonQuery();
        Assert.Equal(7, PrintedParagraphNumbers.Load(database));
    }

    [Fact]
    public void Labels_show_the_printed_number_and_never_invent_one()
    {
        var before = Localizer.Instance.CurrentLanguage;
        try
        {
            Localizer.Instance.SetLanguage(AppLanguages.French);
            Assert.Equal(
                ["(sans numéro imprimé)", "2", "2 (suite)", "3-4", "5", "2", "3"],
                Shifted().Select(paragraph => paragraph.NumberText));
            Assert.Equal("Paragraphe 3-4", Shifted()[3].ParagraphLabel);
            Assert.Contains("2 (suite)", new SavedParagraphViewModel(1, ids[3], "t", "c", 1962, 3, "", DateTime.UtcNow, "").Meta);
        }
        finally
        {
            Localizer.Instance.SetLanguage(before);
        }
    }

    [Theory]
    [InlineData(1, new[] { 1 })] // the opening, shown as having no printed number
    [InlineData(2, new[] { 2, 6 })] // printed twice: both places, never the continuation
    [InlineData(3, new[] { 4, 7 })]
    [InlineData(4, new[] { 4 })] // second printed paragraph held by the same stored one
    [InlineData(5, new[] { 5 })]
    [InlineData(6, new int[0])] // stored number that the PDF does not print
    public void A_typed_number_finds_the_printed_paragraph(int typed, int[] stored)
    {
        Assert.Equal(stored, MainViewModel.FindByPrintedNumber(Shifted(), typed).Select(paragraph => paragraph.ParagraphNumber));
    }

    [Fact]
    public void The_choice_shows_page_and_first_words()
    {
        var choice = new PrintedNumberChoice(Shifted()[5], 2, 2);
        Assert.StartsWith("2/2", choice.Place);
        Assert.Contains("6", choice.Place);
        Assert.Equal("Shifted words 6.", choice.Start);
    }

    [Fact]
    public async Task Search_by_sermon_and_number_uses_the_printed_number()
    {
        await using var context = Context();
        var search = new SermonSearchService(context);

        Assert.Equal([2, 6], (await search.SearchAsync(new SermonSearchQuery(SearchText: "Two Parts", ParagraphNumber: 2))).Select(hit => hit.ParagraphNumber).Order());
        Assert.Equal([4], (await search.SearchAsync(new SermonSearchQuery(SearchText: "Two Parts", ParagraphNumber: 4))).Select(hit => hit.ParagraphNumber));
        Assert.Empty(await search.SearchAsync(new SermonSearchQuery(SearchText: "Two Parts", ParagraphNumber: 7)));
        Assert.Equal([7], (await search.SearchAsync(new SermonSearchQuery(SearchText: "One Part", ParagraphNumber: 7))).Select(hit => hit.ParagraphNumber));
    }

    [Fact]
    public void Favourites_stay_on_their_paragraph_and_a_library_without_the_table_works_as_before()
    {
        using (var context = Context())
        {
            context.FavoriteParagraphs.Add(new FavoriteParagraph { SermonParagraphId = ids[6] });
            context.SaveChanges();
        }

        var saved = Assert.Single(UserState.Read(database).Favorites);
        Assert.Equal(("Shifted words 6.", 6), (saved.Text, saved.Number));

        var old = Path.Combine(folder, "old.db");
        using (var connection = new SqliteConnection($"Data Source={old};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE x (y)";
            command.ExecuteNonQuery();
        }

        Assert.Equal(0, PrintedParagraphNumbers.Load(old));
        Assert.Equal("3", Shifted()[2].NumberText);
        Assert.Equal(3, Assert.Single(MainViewModel.FindByPrintedNumber(Shifted(), 3)).ParagraphNumber);
    }

    public void Dispose()
    {
        var empty = Path.Combine(folder, "none.db");
        new SqliteConnection($"Data Source={empty};Pooling=False").Open();
        PrintedParagraphNumbers.Load(empty); // the numbers are shared by the whole process
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // Windows still holds the file; it is in the temporary folder.
        }
    }

    private List<ParagraphResultViewModel> Shifted()
    {
        using var context = Context();
        return context.SermonParagraphs
            .Where(paragraph => paragraph.Sermon!.SermonCode == "TST1")
            .OrderBy(paragraph => paragraph.ParagraphNumber)
            .ToList()
            .Select(paragraph => new ParagraphResultViewModel(
                paragraph.SermonId, paragraph.Id, "Two Parts", "TST1", 1962, paragraph.ParagraphNumber, "", paragraph.Text, "a.pdf", paragraph.PageNumber))
            .ToList();
    }

    private MessageFlowDbContext Context() =>
        new(new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite($"Data Source={database}").Options);
}

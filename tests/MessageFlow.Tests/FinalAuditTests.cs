using MessageFlow.Search;

namespace MessageFlow.Tests;

/// <summary>Guards for the defects found by the final audit of 1.0.13.</summary>
public sealed class FinalAuditTests
{
    private static string Read(string path) => File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), path));

    [Theory]
    [InlineData("SermonResultsList")]
    [InlineData("ParagraphResultsList")]
    public void The_long_lists_only_build_the_cards_on_screen(string list)
    {
        // The app-wide ScrollViewer style turns virtualization off inside every list; these two
        // must turn it back on for their own ScrollViewer, or the longest sermon takes seconds.
        var main = Read(@"src\MessageFlow.App\MainWindow.xaml");
        var start = main.IndexOf($"<ListBox x:Name=\"{list}\"", StringComparison.Ordinal);
        Assert.True(start > 0);
        var resources = main[start..main.IndexOf("</ListBox.Resources>", start, StringComparison.Ordinal)];
        Assert.DoesNotContain("<ListBox.ItemTemplate>", resources, StringComparison.Ordinal);
        Assert.Matches("TargetType=\"ScrollViewer\"[^/]*>\\s*<Setter Property=\"CanContentScroll\" Value=\"True\" />", resources);
    }

    [Theory]
    [InlineData("Jean lumière", "John")]
    [InlineData("Yohana nuru", "John")]
    [InlineData("lumière ténèbres", null)]
    public void A_book_typed_with_words_is_recognised_so_it_wins_over_a_chosen_chip(string typed, string? book)
    {
        var books = BibleSmartQueryParser.Parse(typed).Books.Select(found => found.Name).ToList();
        Assert.Equal(book is null ? [] : [book], books);
    }

    [Fact]
    public void Clicking_the_bible_scope_chip_keeps_the_book_it_names()
    {
        var code = Read(@"src\MessageFlow.App\ViewModels\MainViewModel.SmartBible.cs");
        Assert.Contains("request.ChosenScope is not { Kind: BibleSearchScopeKind.Book or BibleSearchScopeKind.Chapter }", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_one_time_cleanup_tools_are_no_longer_offered()
    {
        var admin = Read(@"src\MessageFlow.App\AdminToolsWindow.xaml");
        Assert.DoesNotContain("CleanupTestDataCommand", admin, StringComparison.Ordinal);
        Assert.DoesNotContain("CleanupBrotherFrankCircularLettersCommand", admin, StringComparison.Ordinal);
    }
}

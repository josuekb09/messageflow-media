using System.IO;
using MessageFlow.App;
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

    [Theory]
    [InlineData(460, 205, 150)]  // 1920x1080 at 150 %, a sermon open: the buttons were cut off
    [InlineData(460, 260, 230)]  // the same with long French or Kiswahili button texts
    [InlineData(460, 100, 190)]
    [InlineData(820, 205, 230)]
    public void The_projection_buttons_always_fit_in_the_right_panel_or_scroll(double panel, double top, double actions)
    {
        var sizes = RightPanelLayout.Compute(panel, top, actions);
        var shown = Math.Min(actions, sizes.Actions);
        var list = sizes.List > 0 ? sizes.List + RightPanelLayout.ListFrame : 0;
        Assert.True(top + shown + list <= panel, $"{top} + {shown} + {list} > {panel}");
        Assert.InRange(sizes.List, 0, RightPanelLayout.ListMaxHeight);
    }

    [Fact]
    public void A_large_window_keeps_the_whole_already_projected_list()
    {
        var sizes = RightPanelLayout.Compute(820, 205, 230);
        Assert.False(sizes.Compact);
        Assert.Equal(RightPanelLayout.ListMaxHeight, sizes.List);
    }

    [Fact]
    public void Presentation_clickers_also_work_when_the_projector_window_has_the_keyboard()
    {
        var projector = Read(@"src\MessageFlow.App\ProjectWindow.xaml.cs");
        Assert.Contains("Key.Right or Key.Down or Key.Space or Key.PageDown)", projector, StringComparison.Ordinal);
        Assert.Contains("Key.Left or Key.Up or Key.Back or Key.PageUp)", projector, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private void ShowProjectionWindow()")]
    [InlineData("private void ShowWindowedProjectionPreview()")]
    public void The_test_screen_closes_after_the_live_window_exists_or_the_first_projection_is_black(string method)
    {
        var main = Read(@"src\MessageFlow.App\MainWindow.xaml.cs");
        var start = main.IndexOf(method, StringComparison.Ordinal);
        var created = main.IndexOf("projectWindow = new ProjectWindow(viewModel);", start, StringComparison.Ordinal);
        var closed = main.IndexOf("CloseTestProjectionWindow();", start, StringComparison.Ordinal);
        Assert.True(start > 0 && created > start && closed > created);
    }
}

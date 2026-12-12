using System.IO;
using MessageFlow.App.Infrastructure;

namespace MessageFlow.Tests;

/// <summary>
/// "Previous" shows the screen that was on the projector just before: going back from the first
/// screen of a long paragraph opens the previous paragraph on its last screen, so next x N then
/// previous x N always comes back to the same screen.
/// </summary>
public sealed class PreviousScreenRequestTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(true, 1, 0)]
    [InlineData(false, 3, 0)]
    [InlineData(true, 0, 0)]
    public void Start_page_is_the_last_screen_only_after_previous(bool fromPrevious, int pages, int expected)
    {
        Assert.Equal(expected, PreviousScreenRequest.StartPage(fromPrevious, pages));
    }

    [Fact]
    public void A_previous_request_is_used_once()
    {
        var request = new PreviousScreenRequest();
        request.Mark(Now);
        Assert.True(request.Consume(Now.AddMilliseconds(200)));
        Assert.False(request.Consume(Now.AddMilliseconds(300)));
    }

    [Fact]
    public void An_old_request_does_not_change_a_later_click()
    {
        var request = new PreviousScreenRequest();
        request.Mark(Now);
        Assert.False(request.Consume(Now.AddSeconds(10)));
        Assert.False(new PreviousScreenRequest().Consume(Now));
    }

    [Fact]
    public void Both_windows_mark_the_request_before_moving_back()
    {
        foreach (var file in new[] { @"src\MessageFlow.App\MainWindow.xaml.cs", @"src\MessageFlow.App\ProjectWindow.xaml.cs" })
        {
            var text = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), file)).Replace("\r\n", "\n");
            Assert.Contains("viewModel.PreviousScreen.Mark(DateTime.UtcNow);\n", text);
            var mark = text.IndexOf("viewModel.PreviousScreen.Mark(DateTime.UtcNow);", StringComparison.Ordinal);
            var move = text.IndexOf("viewModel.PreviousParagraphCommand.Execute(null);", mark, StringComparison.Ordinal);
            Assert.True(move > mark && move - mark < 120, file);
        }

        var project = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\ProjectWindow.xaml.cs"));
        Assert.Contains("startOnLastPage = viewModel.PreviousScreen.Consume(DateTime.UtcNow);", project);
        Assert.Contains("PreviousScreenRequest.StartPage(fromPrevious: true, projectionPages.Count)", project);
    }
}

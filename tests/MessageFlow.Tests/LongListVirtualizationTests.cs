using System.IO;
using System.Text.RegularExpressions;

namespace MessageFlow.Tests;

/// <summary>
/// The two lists that can hold hundreds of cards (the documents of a library browse and the
/// paragraphs of an open sermon, up to 911) must virtualize. The app-wide ListBox style sets
/// CanContentScroll="False", which builds every card: selecting a search result then took about
/// one second (1.0.12 timing run).
/// </summary>
public class LongListVirtualizationTests
{
    [Theory]
    [InlineData("SermonResultsList")]
    [InlineData("ParagraphResultsList")]
    public void Long_list_virtualizes(string name)
    {
        var xaml = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\MainWindow.xaml"));
        var start = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, name);
        var tag = xaml[start..xaml.IndexOf('>', start)];
        Assert.Matches(new Regex("ScrollViewer\\.CanContentScroll=\"True\""), tag);
        Assert.Matches(new Regex("VirtualizingPanel\\.IsVirtualizing=\"True\""), tag);
    }
}

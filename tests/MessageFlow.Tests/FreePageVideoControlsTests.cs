using System.IO;
using MessageFlow.App.FreePages;

namespace MessageFlow.Tests;

/// <summary>
/// A new video pasted into the page that is on the projector: the controls (play, seek, volume,
/// loop) drive the new video in the preview, not the old one still on the projector.
/// </summary>
public sealed class FreePageVideoControlsTests
{
    private static readonly Guid PageId = Guid.NewGuid();

    private static FreePage LiveVideo(string file) => new() { Id = PageId, Kind = FreePageKind.Video, MediaFileName = file };

    [Fact]
    public void Same_page_and_same_file_is_the_projector_video()
    {
        Assert.True(FreePage.PlaysSameVideo(LiveVideo("a.mp4"), PageId, "a.mp4"));
        Assert.True(FreePage.PlaysSameVideo(LiveVideo("a.mp4"), PageId, "A.MP4"));
    }

    [Fact]
    public void A_new_video_in_the_live_page_is_not_the_projector_video()
    {
        Assert.False(FreePage.PlaysSameVideo(LiveVideo("a.mp4"), PageId, "b.mp4"));
    }

    [Fact]
    public void Another_page_or_no_live_video_is_not_the_projector_video()
    {
        Assert.False(FreePage.PlaysSameVideo(LiveVideo("a.mp4"), Guid.NewGuid(), "a.mp4"));
        Assert.False(FreePage.PlaysSameVideo(null, PageId, "a.mp4"));
        Assert.False(FreePage.PlaysSameVideo(LiveVideo("a.mp4") with { Kind = FreePageKind.Image }, PageId, "a.mp4"));
    }

    [Fact]
    public void The_operator_controls_use_this_rule()
    {
        var source = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\ViewModels\MainViewModel.FreePage.cs"));
        Assert.Contains("FreePage.PlaysSameVideo(liveFreePage, freePageId, freePageMediaFileName)", source);
    }
}

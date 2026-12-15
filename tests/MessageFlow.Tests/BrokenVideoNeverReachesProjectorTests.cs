using System.IO;
using MessageFlow.App.FreePages;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.12 night check (acceptance, FR and EN): "Project" pressed right after pasting a damaged
/// video sent it to the projector before Windows had found out it was damaged (about 6 s later);
/// the projector stayed black and no failure ever came from it. A video now goes to the projector
/// only once the preview has opened it, and a video that does not open within 10 s (preview or
/// projector) is reported as one that cannot be played; the projector then shows what it showed before.
/// </summary>
public sealed class BrokenVideoNeverReachesProjectorTests
{
    [Fact]
    public void A_video_waits_until_the_preview_has_opened_it()
    {
        Assert.False(FreePage.CanProject(FreePageKind.Video, "", "clip.mp4", mediaFailed: false, videoOpened: false, alreadyLive: false));
        Assert.True(FreePage.CanProject(FreePageKind.Video, "", "clip.mp4", mediaFailed: false, videoOpened: true, alreadyLive: false));
    }

    [Fact]
    public void A_video_already_on_the_projector_can_be_played_again()
    {
        Assert.True(FreePage.CanProject(FreePageKind.Video, "", "clip.mp4", mediaFailed: false, videoOpened: false, alreadyLive: true));
    }

    [Fact]
    public void A_failed_or_missing_video_never_goes()
    {
        Assert.False(FreePage.CanProject(FreePageKind.Video, "", "clip.mp4", mediaFailed: true, videoOpened: true, alreadyLive: false));
        Assert.False(FreePage.CanProject(FreePageKind.Video, "", null, mediaFailed: false, videoOpened: true, alreadyLive: false));
    }

    [Fact]
    public void Text_and_pictures_do_not_wait()
    {
        Assert.True(FreePage.CanProject(FreePageKind.Text, "Bienvenue", null, false, false, false));
        Assert.False(FreePage.CanProject(FreePageKind.Text, "  ", null, false, false, false));
        Assert.True(FreePage.CanProject(FreePageKind.Image, "", "photo.png", false, false, false));
        Assert.False(FreePage.CanProject(FreePageKind.Image, "", "photo.png", true, false, false));
    }

    private static string Code(string relative) =>
        File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), relative)).Replace("\r\n", "\n");

    [Fact]
    public void The_preview_shows_a_video_before_it_may_be_projected()
    {
        var window = Code(@"src\MessageFlow.App\MainWindow.FreePage.cs");
        Assert.Contains("var showDraft = viewModel.CanPreviewFreePage || draft.Kind == FreePageKind.Text ? draft : null;", window);
        Assert.Contains("FreePreviewStage.VideoOpened += (_, _) =>", window);
        Assert.Contains("viewModel.ReportFreePageVideoOpened();", window);
        Assert.Contains("viewModel.ReportFreePageVideoFailed(\"the video did not open within 10 s\");", window);

        var model = Code(@"src\MessageFlow.App\ViewModels\MainViewModel.FreePage.cs");
        Assert.Contains("FreePage.CanProject(FreePageKind, FreePageText, freePageMediaFileName, freePageMediaFailed, freePageVideoOpened, IsDraftLiveVideo)", model);
        Assert.Contains("FreePage.CanProject(FreePageKind, FreePageText, freePageMediaFileName, freePageMediaFailed, videoOpened: true, alreadyLive: false)", model);
    }

    [Fact]
    public void The_projector_gives_up_on_a_video_that_never_opens()
    {
        var projector = Code(@"src\MessageFlow.App\ProjectWindow.xaml.cs");
        Assert.Contains("private readonly DispatcherTimer liveVideoWatchdog = new() { Interval = TimeSpan.FromSeconds(10) };", projector);
        Assert.Contains("LiveFreeStage.VideoOpened += (_, _) => liveVideoWatchdog.Stop();", projector);
        Assert.Contains("viewModel.ReportFreePageVideoFailed(\"the video did not open within 10 s\", live: !isTestProjection);", projector);
        // 1.0.13: a new video replaces the screen only once its first picture is decoded.
        Assert.Contains("if (page is { Kind: FreePageKind.Video } && !LiveFreeStage.IsVideoReady)", projector);
        Assert.Contains("var waiting = WaitForFirstPicture(page);", projector);
    }
}

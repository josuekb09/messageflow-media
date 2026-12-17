using System.IO;
using MessageFlow.App.FreePages;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.Video;

namespace MessageFlow.App.ViewModels;

/// <summary>1.0.13 phase 7: "Ready" light, advice for difficult files and "Optimise the video".</summary>
public sealed partial class MainViewModel
{
    private VideoAssessment? draftVideoAssessment;
    private string? assessedVideoPath;
    private RelayCommand? optimizeVideoCommand;
    private RelayCommand? cancelOptimizeVideoCommand;

    /// <summary>The free page shown before a video was projected: it comes back if the video fails.</summary>
    private FreePage? freePageBeforeVideo;

    /// <summary>"Ready" once the first picture is buffered, "Loading…" before; empty for other pages.</summary>
    public string FreePageVideoReadinessText =>
        !IsFreePageVideo || !HasFreePageMedia || freePageMediaFailed ? string.Empty
        : freePageVideoOpened ? Loc.T("Video_Ready")
        : Loc.T("Video_Loading");

    public bool IsFreePageVideoReady => IsFreePageVideo && freePageVideoOpened && !freePageMediaFailed;

    /// <summary>Why the selected video may stutter, or empty.</summary>
    public string VideoAdviceText =>
        draftVideoAssessment is { IsDifficult: true } assessment && IsFreePageVideo && !IsOptimizingVideo && !HasEasyCopy(assessedVideoPath!) &&
        string.Equals(freePageStore.MediaPath(DraftFreePage), assessedVideoPath, StringComparison.OrdinalIgnoreCase)
            ? Loc.F("Video_Difficult", string.Join(", ", assessment.Difficulties.Select(DescribeDifficulty)))
            : string.Empty;

    public bool HasVideoAdvice => VideoAdviceText.Length > 0;

    /// <summary>The easy copy of the video in the editor is being made (or waits for its turn).</summary>
    public bool IsOptimizingVideo => easyCopies?.ProgressOf(DraftVideoOriginal) is not null;

    public double VideoOptimizeProgress => easyCopies?.ProgressOf(DraftVideoOriginal) ?? 0;

    public string VideoOptimizeProgressText =>
        Loc.F(VideoHub.Live?.Playback.IsPlaying == true ? "Video_OptimizeWaiting" : "Video_Optimizing", (int)Math.Round(VideoOptimizeProgress * 100));

    public RelayCommand OptimizeVideoCommand =>
        optimizeVideoCommand ??= new RelayCommand(
            () => _ = OptimizeDraftVideoAsync(),
            () => DraftVideoOriginal is { } original && !IsOptimizingVideo && !HasEasyCopy(original));

    public RelayCommand CancelOptimizeVideoCommand =>
        cancelOptimizeVideoCommand ??= new RelayCommand(() => EasyCopies.Cancel(DraftVideoOriginal), () => IsOptimizingVideo);

    /// <summary>Called about once a second: says when the copy waits for the video on the projector to end.</summary>
    public void RefreshVideoCopyText()
    {
        if (IsOptimizingVideo)
        {
            OnPropertyChanged(nameof(VideoOptimizeProgressText));
        }
    }

    private static string DescribeDifficulty(VideoDifficulty difficulty) => difficulty switch
    {
        VideoDifficulty.Codec => Loc.T("Video_DifficultCodec"),
        VideoDifficulty.FrameRate => Loc.T("Video_DifficultFrameRate"),
        VideoDifficulty.Size => Loc.T("Video_DifficultSize"),
        _ => Loc.T("Video_DifficultBitrate")
    };

    private void RaiseVideoReadiness()
    {
        OnPropertyChanged(nameof(FreePageVideoReadinessText));
        OnPropertyChanged(nameof(IsFreePageVideoReady));
        OnPropertyChanged(nameof(VideoAdviceText));
        OnPropertyChanged(nameof(HasVideoAdvice));
        OnPropertyChanged(nameof(IsOptimizingVideo));
        OnPropertyChanged(nameof(VideoOptimizeProgress));
        OnPropertyChanged(nameof(VideoOptimizeProgressText));
        OptimizeVideoCommand.RaiseCanExecuteChanged();
        CancelOptimizeVideoCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Reads the selected video once it is open, to say whether it should be optimised.</summary>
    private async Task AssessDraftVideoAsync()
    {
        var path = IsFreePageVideo ? freePageStore.MediaPath(DraftFreePage) : null;
        if (path is null || string.Equals(path, assessedVideoPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        assessedVideoPath = path;
        draftVideoAssessment = null;
        try
        {
            var assessment = await VideoOptimizer.AssessAsync(path);
            if (string.Equals(path, assessedVideoPath, StringComparison.OrdinalIgnoreCase))
            {
                draftVideoAssessment = assessment;
                if (assessment is not null)
                {
                    App.LogStartupMessage(
                        $"Video {Path.GetFileName(path)}: {assessment.Codec} {assessment.Width}x{assessment.Height} {assessment.FramesPerSecond:0.##} fps {assessment.MegabitsPerSecond:0.#} Mbit/s; difficult: {string.Join(",", assessment.Difficulties)}.");
                }
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Video could not be assessed.", ex);
        }

        RaiseVideoReadiness();
        if (draftVideoAssessment is { } found && SameFile(path, DraftVideoOriginal) && EasyVideoCopies.IsNeeded(found) && !EasyCopies.WasStopped(path))
        {
            // F4: a heavy video gets its easy copy by itself; the original can be projected meanwhile.
            await OptimizeDraftVideoAsync();
        }
    }

    private async Task OptimizeDraftVideoAsync()
    {
        var original = DraftVideoOriginal;
        if (original is null || !File.Exists(original) || HasEasyCopy(original))
        {
            return;
        }

        if (VideoOptimizer.FindFfmpeg() is null)
        {
            FreePageMessage = Loc.T("Video_NoFfmpeg");
            return;
        }

        var duration = draftVideoAssessment?.Duration ?? TimeSpan.Zero;
        if (duration <= TimeSpan.Zero)
        {
            duration = (await VideoOptimizer.AssessAsync(original))?.Duration ?? TimeSpan.Zero;
        }

        FreePageMessage = string.Empty;
        App.LogStartupMessage($"Easy copy of {Path.GetFileName(original)} started.");
        EasyCopies.Start(original, FreePageStore.EasyCopyPath(original), duration);
    }

    private static bool HasEasyCopy(string original) => File.Exists(FreePageStore.EasyCopyPath(original));

    private string? DraftVideoOriginal => IsFreePageVideo ? freePageStore.MediaPath(DraftFreePage) : null;

    private EasyVideoCopies? easyCopies;

    /// <summary>Conversions in the background; they go on while the operator does something else.</summary>
    private EasyVideoCopies EasyCopies
    {
        get
        {
            if (easyCopies is null)
            {
                easyCopies = new EasyVideoCopies((input, output, duration, progress, cancellation) =>
                    VideoOptimizer.FindFfmpeg() is { } ffmpeg
                        ? VideoOptimizer.OptimizeAsync(ffmpeg, input, output, duration, progress, cancellation)
                        : Task.FromResult<string?>("ffmpeg is missing"));
                easyCopies.Changed += original =>
                {
                    if (SameFile(original, DraftVideoOriginal))
                    {
                        RaiseVideoReadiness();
                    }
                };
                easyCopies.Finished += OnEasyCopyFinished;
            }

            return easyCopies;
        }
    }

    /// <summary>MessageFlow closes: no converter is left running.</summary>
    public void StopVideoCopies() => easyCopies?.CancelAll();

    private void OnEasyCopyFinished(string original, string? failure)
    {
        App.LogStartupMessage($"Easy copy of {Path.GetFileName(original)}: {failure ?? "done"}.");
        if (!SameFile(original, DraftVideoOriginal))
        {
            return;
        }

        FreePageMessage = Loc.T(failure switch
        {
            null => "Video_Optimized",
            "cancelled" => "Video_OptimizeCancelled",
            _ => "Video_OptimizeFailed"
        });
        if (failure is null && !IsDraftLiveVideo)
        {
            // The preview opens the copy at once, so that it is the one projected, already buffered.
            freePageMediaFailed = false;
            freePageVideoOpened = false;
            OnPropertyChanged(nameof(CanProjectFreePage));
            ProjectFreePageCommand.RaiseCanExecuteChanged();
            FreePageVideoRequested?.Invoke(false, "reload", 0);
        }

        RaiseVideoReadiness();
    }

    private static bool SameFile(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>A video larger than this is copied in the background: the window never freezes.</summary>
    private const long BackgroundCopyFrom = 20_000_000;

    private int videoImport;

    private async Task ImportLargeVideoAsync(string path)
    {
        var import = ++videoImport;
        FreePageMessage = Loc.T("Video_Copying");
        try
        {
            var name = await Task.Run(() => freePageStore.ImportMediaFile(path));
            if (import != videoImport)
            {
                // The operator chose something else meanwhile.
                File.Delete(Path.Combine(freePageStore.MediaDirectory, name));
                return;
            }

            UseFreePageMedia(() => name, FreePageKind.Video);
        }
        catch (Exception ex)
        {
            App.LogStartupError("The video could not be copied.", ex);
            if (import == videoImport)
            {
                FreePageMessage = Loc.F("FreePage_SaveFailed", ex.Message);
            }
        }
    }
}

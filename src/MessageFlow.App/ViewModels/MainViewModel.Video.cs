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
    private bool isOptimizingVideo;
    private double videoOptimizeProgress;
    private CancellationTokenSource? optimizeCancellation;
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
        draftVideoAssessment is { IsDifficult: true } assessment && IsFreePageVideo && !isOptimizingVideo &&
        string.Equals(freePageStore.MediaPath(DraftFreePage), assessedVideoPath, StringComparison.OrdinalIgnoreCase)
            ? Loc.F("Video_Difficult", string.Join(", ", assessment.Difficulties.Select(DescribeDifficulty)))
            : string.Empty;

    public bool HasVideoAdvice => VideoAdviceText.Length > 0;

    public bool IsOptimizingVideo
    {
        get => isOptimizingVideo;
        private set
        {
            if (SetProperty(ref isOptimizingVideo, value))
            {
                OnPropertyChanged(nameof(VideoAdviceText));
                OnPropertyChanged(nameof(HasVideoAdvice));
                OptimizeVideoCommand.RaiseCanExecuteChanged();
                CancelOptimizeVideoCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public double VideoOptimizeProgress
    {
        get => videoOptimizeProgress;
        private set
        {
            if (SetProperty(ref videoOptimizeProgress, value))
            {
                OnPropertyChanged(nameof(VideoOptimizeProgressText));
            }
        }
    }

    public string VideoOptimizeProgressText => Loc.F("Video_Optimizing", (int)Math.Round(videoOptimizeProgress * 100));

    public RelayCommand OptimizeVideoCommand =>
        optimizeVideoCommand ??= new RelayCommand(
            () => _ = OptimizeDraftVideoAsync(),
            () => IsFreePageVideo && HasFreePageMedia && !isOptimizingVideo);

    public RelayCommand CancelOptimizeVideoCommand =>
        cancelOptimizeVideoCommand ??= new RelayCommand(() => optimizeCancellation?.Cancel(), () => isOptimizingVideo);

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
        OptimizeVideoCommand.RaiseCanExecuteChanged();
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
    }

    private async Task OptimizeDraftVideoAsync()
    {
        var input = freePageStore.MediaPath(DraftFreePage);
        if (input is null || !File.Exists(input) || isOptimizingVideo)
        {
            return;
        }

        var ffmpeg = VideoOptimizer.FindFfmpeg();
        if (ffmpeg is null)
        {
            FreePageMessage = Loc.T("Video_NoFfmpeg");
            return;
        }

        var duration = draftVideoAssessment?.Duration ?? TimeSpan.Zero;
        if (duration <= TimeSpan.Zero)
        {
            duration = (await VideoOptimizer.AssessAsync(input))?.Duration ?? TimeSpan.Zero;
        }

        var output = Path.Combine(Path.GetTempPath(), $"{Path.GetFileNameWithoutExtension(input)}-1080p30-{Guid.NewGuid():N}.mp4");
        optimizeCancellation = new CancellationTokenSource();
        VideoOptimizeProgress = 0;
        IsOptimizingVideo = true;
        FreePageMessage = string.Empty;
        App.LogStartupMessage($"Optimising video {Path.GetFileName(input)} with {ffmpeg}.");
        try
        {
            var progress = new Progress<double>(done => VideoOptimizeProgress = done);
            var failure = await VideoOptimizer.OptimizeAsync(ffmpeg, input, output, duration, progress, optimizeCancellation.Token);
            if (failure is not null)
            {
                App.LogStartupMessage($"Video optimisation stopped: {failure}");
                FreePageMessage = failure == "cancelled" ? Loc.T("Video_OptimizeCancelled") : Loc.T("Video_OptimizeFailed");
                return;
            }

            var name = FreePageName;
            if (UseFreePageMedia(() => freePageStore.ImportMediaFile(output), FreePageKind.Video))
            {
                FreePageName = name;
                FreePageMessage = Loc.T("Video_Optimized");
                App.LogStartupMessage($"Video optimised: {Path.GetFileName(output)}.");
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Video optimisation failed.", ex);
            FreePageMessage = Loc.T("Video_OptimizeFailed");
        }
        finally
        {
            IsOptimizingVideo = false;
            optimizeCancellation.Dispose();
            optimizeCancellation = null;
            try
            {
                if (File.Exists(output))
                {
                    File.Delete(output);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}

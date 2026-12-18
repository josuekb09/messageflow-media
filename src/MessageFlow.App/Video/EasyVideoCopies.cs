using System.IO;

namespace MessageFlow.App.Video;

/// <summary>
/// 1.0.13 F4: makes the easy copy (H.264 1080p) of heavy videos in the background, one at a time.
/// The original is only read. The copy appears under its final name once it is complete, so a half
/// written file can never be projected. Used on one thread (the WPF dispatcher in the app).
/// </summary>
public sealed class EasyVideoCopies
{
    /// <summary>Converts input into output; null on success, "cancelled", or why it failed.</summary>
    public delegate Task<string?> Converter(string input, string output, TimeSpan duration, IProgress<double> progress, CancellationToken cancellationToken);

    private sealed record Job(string Original, string Copy, TimeSpan Duration, CancellationTokenSource Cancellation)
    {
        public double Progress { get; set; }
    }

    private readonly Converter convert;
    private readonly List<Job> jobs = [];
    private readonly HashSet<string> stopped = new(StringComparer.OrdinalIgnoreCase);
    private bool running;

    public EasyVideoCopies(Converter convert) => this.convert = convert;

    /// <summary>Progress or state changed for this original.</summary>
    public event Action<string>? Changed;

    /// <summary>One copy is finished: the original, and null or why it failed.</summary>
    public event Action<string, string?>? Finished;

    /// <summary>HEVC, 4K or a high bitrate stutter; 50 or 60 pictures per second in easy H.264 do not.</summary>
    public static bool IsNeeded(VideoAssessment assessment) =>
        assessment.Difficulties.Any(difficulty => difficulty != VideoDifficulty.FrameRate);

    /// <summary>Share done (0..1) when the video is being converted or waits for its turn, else null.</summary>
    public double? ProgressOf(string? original) => Find(original)?.Progress;

    /// <summary>The operator cancelled it, or it failed: it does not start again by itself.</summary>
    public bool WasStopped(string original) => stopped.Contains(original);

    public void Start(string original, string copy, TimeSpan duration)
    {
        if (Find(original) is not null || File.Exists(copy))
        {
            return;
        }

        stopped.Remove(original);
        jobs.Add(new Job(original, copy, duration, new CancellationTokenSource()));
        Changed?.Invoke(original);
        if (!running)
        {
            _ = RunAsync();
        }
    }

    public void Cancel(string? original) => Find(original)?.Cancellation.Cancel();

    /// <summary>MessageFlow closes: the converter stops with it.</summary>
    public void CancelAll()
    {
        foreach (var job in jobs.ToList())
        {
            job.Cancellation.Cancel();
        }
    }

    private Job? Find(string? original) =>
        original is null ? null : jobs.FirstOrDefault(job => string.Equals(job.Original, original, StringComparison.OrdinalIgnoreCase));

    private async Task RunAsync()
    {
        running = true;
        while (jobs.Count > 0)
        {
            var job = jobs[0];
            var failure = await ConvertAsync(job);
            jobs.Remove(job);
            job.Cancellation.Dispose();
            if (failure is not null)
            {
                stopped.Add(job.Original);
            }

            Changed?.Invoke(job.Original);
            Finished?.Invoke(job.Original, failure);
        }

        running = false;
    }

    private async Task<string?> ConvertAsync(Job job)
    {
        if (job.Cancellation.IsCancellationRequested)
        {
            return "cancelled";
        }

        var partial = Path.ChangeExtension(job.Copy, ".part.mp4");
        try
        {
            var progress = new Progress<double>(done =>
            {
                job.Progress = done;
                Changed?.Invoke(job.Original);
            });
            var failure = await convert(job.Original, partial, job.Duration, progress, job.Cancellation.Token);
            if (failure is null && File.Exists(job.Original))
            {
                File.Move(partial, job.Copy, overwrite: true);
            }

            return failure;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
        finally
        {
            try
            {
                File.Delete(partial);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}

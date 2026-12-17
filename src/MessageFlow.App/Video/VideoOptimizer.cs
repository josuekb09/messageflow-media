using System.Diagnostics;
using System.Globalization;
using System.IO;
using LibVLCSharp.Shared;

namespace MessageFlow.App.Video;

/// <summary>Why a video is hard to play smoothly on a church PC.</summary>
public enum VideoDifficulty
{
    /// <summary>HEVC (iPhone), VP9, AV1: often no hardware decoding on older PCs.</summary>
    Codec,

    /// <summary>More than 31 frames per second (phones film at 60).</summary>
    FrameRate,

    /// <summary>Larger than 1920x1080 (4K).</summary>
    Size,

    /// <summary>More than 15 Mbit/s.</summary>
    Bitrate
}

public sealed record VideoAssessment(string Codec, int Width, int Height, double FramesPerSecond, double MegabitsPerSecond, TimeSpan Duration, IReadOnlyList<VideoDifficulty> Difficulties)
{
    public bool IsDifficult => Difficulties.Count > 0;
}

/// <summary>
/// 1.0.13 phase 7: "Optimise the video" converts a difficult file (iPhone HEVC, 4K, 60 fps, high
/// bitrate) to H.264 1080p 30 fps with AAC sound, which every PC plays, with progress. The
/// original file is never changed. Uses ffmpeg.exe shipped in the ffmpeg folder of MessageFlow.
/// </summary>
public static class VideoOptimizer
{
    public const double MaxFramesPerSecond = 31;
    public const double MaxMegabitsPerSecond = 15;

    private static readonly string[] EasyCodecs = ["h264", "avc1", "mp4v", "mpgv", "mp2v", "wmv3", "wmv2", "vc1", "wvc1"];

    /// <summary>ffmpeg.exe next to MessageFlow (ffmpeg\ffmpeg.exe), else on the PATH; null when absent.</summary>
    public static string? FindFfmpeg()
    {
        foreach (var candidate in new[]
                 {
                     Path.Combine(AppContext.BaseDirectory, "ffmpeg", "ffmpeg.exe"),
                     Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe")
                 })
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(folder.Trim('"'), "ffmpeg.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return null;
    }

    /// <summary>The rules: pure, so they are tested without a file.</summary>
    public static IReadOnlyList<VideoDifficulty> Difficulties(string codec, int width, int height, double framesPerSecond, double megabitsPerSecond)
    {
        var found = new List<VideoDifficulty>();
        if (!string.IsNullOrWhiteSpace(codec) && !EasyCodecs.Contains(codec.Trim().ToLowerInvariant()))
        {
            found.Add(VideoDifficulty.Codec);
        }

        if (framesPerSecond > MaxFramesPerSecond)
        {
            found.Add(VideoDifficulty.FrameRate);
        }

        // A portrait phone video is 1080 wide: compare the long and the short side.
        if (Math.Max(width, height) > 1920 || Math.Min(width, height) > 1080)
        {
            found.Add(VideoDifficulty.Size);
        }

        if (megabitsPerSecond > MaxMegabitsPerSecond)
        {
            found.Add(VideoDifficulty.Bitrate);
        }

        return found;
    }

    /// <summary>Reads codec, size, frame rate and bitrate with LibVLC. Null when the file cannot be read.</summary>
    public static async Task<VideoAssessment?> AssessAsync(string path, CancellationToken cancellationToken = default)
    {
        var libVlc = VlcRuntime.TryGet(out _);
        if (libVlc is null || !File.Exists(path))
        {
            return null;
        }

        var media = new Media(libVlc, path, FromType.FromPath);
        try
        {
            return await AssessParsedAsync(media, path, cancellationToken);
        }
        finally
        {
            // LibVLC's parser thread may still hold the media just after "parsed": release it later.
            _ = Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => media.Dispose(), TaskScheduler.Default);
        }
    }

    private static async Task<VideoAssessment?> AssessParsedAsync(Media media, string path, CancellationToken cancellationToken)
    {
        var status = await media.Parse(MediaParseOptions.ParseLocal, timeout: 15000, cancellationToken);
        if (status != MediaParsedStatus.Done)
        {
            return null;
        }

        var video = media.Tracks.FirstOrDefault(track => track.TrackType == TrackType.Video);
        if (video.TrackType != TrackType.Video)
        {
            return null;
        }

        var codec = FourCc(video.Codec);
        var data = video.Data.Video;
        var fps = data.FrameRateDen == 0 ? 0 : (double)data.FrameRateNum / data.FrameRateDen;
        var duration = TimeSpan.FromMilliseconds(Math.Max(0, media.Duration));
        var megabits = duration.TotalSeconds > 0.5 ? new FileInfo(path).Length * 8 / duration.TotalSeconds / 1_000_000 : 0;
        return new VideoAssessment(codec, (int)data.Width, (int)data.Height, fps, megabits, duration,
            Difficulties(codec, (int)data.Width, (int)data.Height, fps, megabits));
    }

    /// <summary>Arguments of the conversion: H.264 High 4.1, at most 1920x1080 (never enlarged), 30 fps, AAC stereo.</summary>
    /// <param name="hdr">iPhone HDR (HLG) or HDR10: the colours are brought back to a normal screen, else they look washed out.</param>
    public static IReadOnlyList<string> BuildArguments(string input, string output, bool hdr = false) =>
    [
        "-hide_banner", "-nostdin", "-y",
        "-i", input,
        "-map", "0:v:0", "-map", "0:a:0?",
        "-vf", "scale='min(1920,iw)':'min(1080,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2,fps=30," + (hdr ? ToneMap : string.Empty) + "format=yuv420p",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", "-maxrate", "8M", "-bufsize", "16M",
        "-profile:v", "high", "-level:v", "4.1",
        .. hdr ? (string[])["-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709"] : [],
        "-c:a", "aac", "-b:a", "192k", "-ac", "2", "-ar", "48000",
        "-movflags", "+faststart",
        "-progress", "pipe:1", "-nostats",
        output
    ];

    private const string ToneMap = "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,";

    /// <summary>The colour curve ffmpeg prints for the picture: HLG (iPhone) or PQ (HDR10).</summary>
    public static bool IsHdr(string ffmpegDescription) =>
        ffmpegDescription.Contains("arib-std-b67", StringComparison.Ordinal) || ffmpegDescription.Contains("smpte2084", StringComparison.Ordinal);

    private static async Task<bool> IsHdrAsync(string ffmpeg, string input, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var argument in new[] { "-hide_banner", "-nostdin", "-i", input })
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start)!;
            return IsHdr(await process.StandardError.ReadToEndAsync(cancellationToken));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Share done (0..1) from a "-progress" line (out_time_us / out_time_ms), or null.</summary>
    public static double? ParseProgress(string? line, TimeSpan duration)
    {
        if (string.IsNullOrEmpty(line) || duration <= TimeSpan.Zero)
        {
            return null;
        }

        if (line == "progress=end")
        {
            return 1;
        }

        var separator = line.IndexOf('=');
        if (separator < 0)
        {
            return null;
        }

        var key = line[..separator];
        if (key is not ("out_time_us" or "out_time_ms") ||
            !long.TryParse(line[(separator + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var microseconds))
        {
            return null;
        }

        // ffmpeg writes microseconds under both names.
        return Math.Clamp(microseconds / 1_000_000.0 / duration.TotalSeconds, 0, 1);
    }

    /// <summary>
    /// Converts <paramref name="input"/> into <paramref name="output"/>. Returns null on success,
    /// else why it failed. A cancelled or failed conversion leaves no output file.
    /// </summary>
    public static async Task<string?> OptimizeAsync(string ffmpeg, string input, string output, TimeSpan duration, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        bool hdr;
        try
        {
            hdr = await IsHdrAsync(ffmpeg, input, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return "cancelled";
        }

        var failure = await ConvertAsync(ffmpeg, input, output, hdr, duration, progress, cancellationToken);
        // Unusual colour data: better a copy with plain colours than none.
        return failure is null or "cancelled" || !hdr ? failure : await ConvertAsync(ffmpeg, input, output, hdr: false, duration, progress, cancellationToken);
    }

    private static async Task<string?> ConvertAsync(string ffmpeg, string input, string output, bool hdr, TimeSpan duration, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in BuildArguments(input, output, hdr))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        var errors = new System.Text.StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null && errors.Length < 8000)
            {
                errors.AppendLine(e.Data);
            }
        };
        process.OutputDataReceived += (_, e) =>
        {
            if (ParseProgress(e.Data, duration) is { } done)
            {
                progress?.Report(done);
            }
        };

        try
        {
            process.Start();
            // Only the time nothing else needs: a projection in progress stays smooth.
            process.PriorityClass = ProcessPriorityClass.Idle;
            BackgroundProcess.EndWithMessageFlow(process);
            // Stopped at once, also while MessageFlow is closing.
            using var stop = cancellationToken.Register(() => TryKill(process));
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await WaitAsync(process, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            TryDelete(output);
            return "cancelled";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            TryDelete(output);
            return ex.Message;
        }

        if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0)
        {
            TryDelete(output);
            var text = errors.ToString().Trim();
            return text.Length == 0 ? $"ffmpeg exit code {process.ExitCode}" : text[Math.Max(0, text.Length - 400)..];
        }

        progress?.Report(1);
        return null;
    }

    /// <summary>True while a video plays on the projector: the conversion waits (it made 1 picture in 7 disappear).</summary>
    public static Func<bool> MustWait { get; set; } = static () => VideoHub.Live?.Playback.IsPlaying == true;

    private static async Task WaitAsync(Process process, CancellationToken cancellationToken)
    {
        var exit = process.WaitForExitAsync(cancellationToken);
        var waiting = false;
        while (await Task.WhenAny(exit, Task.Delay(500, CancellationToken.None)) != exit)
        {
            if (MustWait() != waiting && !process.HasExited)
            {
                waiting = !waiting;
                if (waiting)
                {
                    BackgroundProcess.Suspend(process);
                }
                else
                {
                    BackgroundProcess.Resume(process);
                }
            }
        }

        await exit;
    }

    private static string FourCc(uint codec)
    {
        var chars = new[] { (char)(codec & 0xFF), (char)((codec >> 8) & 0xFF), (char)((codec >> 16) & 0xFF), (char)((codec >> 24) & 0xFF) };
        return new string(chars).Trim('\0', ' ');
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

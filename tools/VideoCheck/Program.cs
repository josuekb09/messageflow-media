using System.IO;
using System.Diagnostics;
using System.Text;
using MessageFlow.App.Video;

// 1.0.13 phase 7: real decoding check of the LibVLC player and of "Optimise the video".
// Usage: VideoCheck <work folder> [real video files or folders...]
if (args.Length > 3 && args[0] == "--bench")
{
    VlcRuntime.LibraryDirectory = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
    return Bench.Run(args[1], int.Parse(args[2]), args[3..]);
}

var work = args.Length > 0 ? args[0] : @"E:\Cache\mf\video";
var clips = Path.Combine(work, "clips");
var optimised = Path.Combine(work, "optimised");
Directory.CreateDirectory(clips);
Directory.CreateDirectory(optimised);
var report = new StringBuilder();
var failures = 0;

void Line(string text)
{
    Console.WriteLine(text);
    report.AppendLine(text);
}

void Check(bool ok, string what)
{
    if (!ok)
    {
        failures++;
    }

    Line($"  [{(ok ? "OK" : "FAIL")}] {what}");
}

var ffmpeg = VideoOptimizer.FindFfmpeg() ?? throw new InvalidOperationException("ffmpeg not found");
Line($"ffmpeg: {ffmpeg}");
VlcRuntime.LibraryDirectory = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
_ = VlcRuntime.TryGet(out var vlcError);
Line($"LibVLC: {(vlcError is null ? "ok" : vlcError)}");

void Make(string name, string arguments)
{
    var path = Path.Combine(clips, name);
    if (File.Exists(path))
    {
        return;
    }

    var start = new ProcessStartInfo(ffmpeg, "-hide_banner -loglevel error -y " + arguments + $" \"{path}\"") { UseShellExecute = false, CreateNoWindow = true };
    using var process = Process.Start(start)!;
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"ffmpeg could not make {name}");
    }
}

// Noise on every frame: a genuine picture never has a flat 16x16 block, so any flat block is an artefact.
Make("h264-1080p30.mp4", "-f lavfi -i testsrc2=size=1920x1080:rate=30 -f lavfi -i sine=frequency=440:sample_rate=48000 -t 8 -vf noise=alls=30:allf=t -c:v libx264 -preset veryfast -crf 23 -pix_fmt yuv420p -c:a aac -shortest");
Make("iphone-hevc-10bit-1080p60.mov", "-f lavfi -i testsrc2=size=1920x1080:rate=60 -f lavfi -i sine=frequency=330:sample_rate=48000 -t 8 -vf noise=alls=30:allf=t,format=yuv420p10le -c:v libx265 -preset ultrafast -b:v 40M -tag:v hvc1 -x265-params log-level=error -c:a aac -shortest");
Make("h264-4k60-60M.mp4", "-f lavfi -i testsrc2=size=3840x2160:rate=60 -t 6 -vf noise=alls=30:allf=t -c:v libx264 -preset ultrafast -b:v 60M -pix_fmt yuv420p");
Make("portrait-h264-1080x1920.mp4", "-f lavfi -i testsrc2=size=1080x1920:rate=30 -t 5 -vf noise=alls=30:allf=t -c:v libx264 -preset veryfast -crf 23 -pix_fmt yuv420p");
// A phone held upright: landscape pixels with a 90° rotation flag.
{
    var rotated = Path.Combine(clips, "rotated-phone-h264.mp4");
    if (!File.Exists(rotated))
    {
        var start = new ProcessStartInfo(ffmpeg, $"-hide_banner -loglevel error -y -display_rotation 90 -i \"{Path.Combine(clips, "h264-1080p30.mp4")}\" -c copy \"{rotated}\"") { UseShellExecute = false, CreateNoWindow = true };
        using var process = Process.Start(start)!;
        process.WaitForExit();
    }
}

var broken = Path.Combine(clips, "broken-random.mp4");
if (!File.Exists(broken))
{
    var bytes = new byte[2_000_000];
    new Random(13).NextBytes(bytes);
    File.WriteAllBytes(broken, bytes);
}

var truncated = Path.Combine(clips, "truncated-no-index.mp4");
if (!File.Exists(truncated))
{
    var whole = File.ReadAllBytes(Path.Combine(clips, "h264-1080p30.mp4"));
    File.WriteAllBytes(truncated, whole[..(whole.Length / 3)]);
}

async Task<VideoPlayback?> OpenAsync(string path, bool hardware, TimeSpan limit)
{
    var playback = new VideoPlayback(path) { PreferHardware = hardware };
    var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    playback.Ready += () => ready.TrySetResult(true);
    playback.Failed += _ => ready.TrySetResult(false);
    var watch = Stopwatch.StartNew();
    playback.Open();
    var finished = await Task.WhenAny(ready.Task, Task.Delay(limit));
    var ok = finished == ready.Task && ready.Task.Result;
    Line($"  open ({(hardware ? "hardware first" : "software")}): {(ok ? $"ready in {watch.ElapsedMilliseconds} ms" : $"not ready ({playback.FailureDetail ?? "timeout"})")}, decoding: {(playback.UsesHardwareDecoding ? "hardware" : "software")}{(playback.FailureDetail is { } why && ok ? $" ({why})" : string.Empty)}");
    if (!ok)
    {
        playback.Dispose();
        return null;
    }

    return playback;
}

// Flat blocks of any colour are counted on the noisy source clips only: a re-encoded copy may
// legitimately smooth the noise away. Green and grey flat blocks (decoder failures) count everywhere.
var flatLimit = 0.02;
var flatShares = new List<double>();

bool CleanFrame(VideoPlayback playback, string when)
{
    var frame = playback.CopyFrameBytes();
    if (frame is null)
    {
        Check(false, $"{when}: no picture");
        return false;
    }

    var green = FrameCheck.FlatGreenShare(frame, playback.Width, playback.Height);
    var grey = FrameCheck.FlatGreyShare(frame, playback.Width, playback.Height);
    var flat = FrameCheck.FlatShare(frame, playback.Width, playback.Height);
    flatShares.Add(flat);
    // On a re-encoded copy the test pattern's own green bar can become flat: there the
    // hardware / software comparison below is the artefact check.
    var ok = flatLimit >= 1 || (green < 0.005 && grey < 0.005 && flat < flatLimit);
    Check(ok, $"{when}: {playback.Width}x{playback.Height}, flat blocks {flat:P1} (green {green:P1}, grey {grey:P1})");
    return ok;
}

(int, int)? expectedSize = null;

async Task PlayAndCheck(string path, bool hardware)
{
    using var playback = await OpenAsync(path, hardware, TimeSpan.FromSeconds(15));
    if (playback is null)
    {
        Check(false, "the video opens");
        return;
    }

    CleanFrame(playback, "first picture (buffered, before Play)");
    var name = Path.GetFileName(path);
    var (expectedWidth, expectedHeight) = expectedSize ?? (name.Contains("portrait") || name.Contains("rotated") ? (608, 1080) : (1920, 1080));
    Check(playback.Width == expectedWidth && playback.Height == expectedHeight, $"picture size {playback.Width}x{playback.Height} (expected {expectedWidth}x{expectedHeight}, upright)");
    var pausedAt = playback.Position;
    await Task.Delay(700);
    Check(!playback.IsPlaying && playback.Position - pausedAt < TimeSpan.FromMilliseconds(200), $"waits on its first picture until Play (position {playback.Position.TotalSeconds:0.00} s)");
    playback.Play(withSound: false);
    for (var second = 1; second <= 3; second++)
    {
        await Task.Delay(1000);
        CleanFrame(playback, $"playing, {playback.Position.TotalSeconds:0.0} s");
    }

    Check(playback.Position > TimeSpan.FromSeconds(2), $"plays at normal speed (position {playback.Position.TotalSeconds:0.0} s after 3 s)");
    playback.Seek(TimeSpan.FromSeconds(1));
    // A 4K file with one key frame at the start needs more time to land on 1 s.
    await Task.Delay(2000);
    Check(playback.Position < TimeSpan.FromSeconds(3.5), $"seek back to 1 s (now {playback.Position.TotalSeconds:0.0} s, 2 s later)");
    CleanFrame(playback, "after seek");
}

var playable = new[] { "h264-1080p30.mp4", "iphone-hevc-10bit-1080p60.mov", "h264-4k60-60M.mp4", "portrait-h264-1080x1920.mp4", "rotated-phone-h264.mp4" }
    .Select(name => Path.Combine(clips, name)).ToList();
var real = args.Skip(1).SelectMany(arg => Directory.Exists(arg)
        ? Directory.EnumerateFiles(arg).Where(file => MessageFlow.App.FreePages.FreePageStore.IsVideoFile(file))
        : File.Exists(arg) ? [arg] : [])
    .ToList();
Line(real.Count == 0 ? "Real phone videos: none given (test-videos\\ not found)." : $"Real videos: {real.Count}");

foreach (var path in playable.Concat(real))
{
    Line($"\n== {Path.GetFileName(path)} ({new FileInfo(path).Length / 1_000_000.0:0.0} MB)");
    var assessment = await VideoOptimizer.AssessAsync(path);
    Line(assessment is null ? "  assessment: unreadable" : $"  {assessment.Codec} {assessment.Width}x{assessment.Height} {assessment.FramesPerSecond:0.##} fps {assessment.MegabitsPerSecond:0.#} Mbit/s, difficult: [{string.Join(", ", assessment.Difficulties)}]");
    var isReal = real.Contains(path);
    if (isReal && assessment is not null)
    {
        // Real footage may be legitimately flat (a dark screen, a wall): no flat-block limit,
        // hardware and software must agree; the size is the file's own, never enlarged.
        expectedSize = VideoFrameSize.Fit(assessment.Width, assessment.Height);
        flatLimit = 1;
    }

    flatShares.Clear();
    await PlayAndCheck(path, hardware: true);
    var realHardwareFlat = flatShares.DefaultIfEmpty().Average();
    flatShares.Clear();
    await PlayAndCheck(path, hardware: false);
    var realSoftwareFlat = flatShares.DefaultIfEmpty().Average();
    if (isReal)
    {
        Check(Math.Abs(realHardwareFlat - realSoftwareFlat) < 0.02, $"real video: hardware and software pictures alike (flat blocks {realHardwareFlat:P1} / {realSoftwareFlat:P1})");
        SavePicture(path, Path.Combine(work, Path.GetFileNameWithoutExtension(path) + ".png"));
        expectedSize = null;
        flatLimit = 0.02;
    }

    if (assessment is { IsDifficult: true })
    {
        var output = Path.Combine(optimised, Path.GetFileNameWithoutExtension(path) + "-1080p30.mp4");
        var watch = Stopwatch.StartNew();
        var steps = new List<double>();
        var failure = await VideoOptimizer.OptimizeAsync(ffmpeg, path, output, assessment.Duration, new Progress<double>(steps.Add), CancellationToken.None);
        Check(failure is null, $"optimised in {watch.Elapsed.TotalSeconds:0.0} s ({steps.Count} progress reports){(failure is null ? string.Empty : ": " + failure)}");
        if (failure is null)
        {
            var after = await VideoOptimizer.AssessAsync(output);
            Check(after is { IsDifficult: false, Codec: "h264" } && Math.Abs(after.FramesPerSecond - 30) < 0.5 && after.Height <= 1080 && after.Width <= 1920,
                $"result: {after?.Codec} {after?.Width}x{after?.Height} {after?.FramesPerSecond:0.##} fps {after?.MegabitsPerSecond:0.#} Mbit/s");
            Check(steps.Count > 0 && steps[^1] >= 0.99, "progress reached 100 %");
            flatLimit = 1;
            flatShares.Clear();
            await PlayAndCheck(output, hardware: true);
            var hardwareFlat = flatShares.Average();
            flatShares.Clear();
            await PlayAndCheck(output, hardware: false);
            var softwareFlat = flatShares.Average();
            Check(Math.Abs(hardwareFlat - softwareFlat) < 0.01, $"optimised copy: hardware and software pictures alike (flat blocks {hardwareFlat:P1} / {softwareFlat:P1}: from the encoding, not the decoding)");
            flatLimit = 0.02;
        }
    }
}

foreach (var path in new[] { broken, truncated })
{
    Line($"\n== {Path.GetFileName(path)} (must fail cleanly)");
    var playback = new VideoPlayback(path);
    var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    playback.Ready += () => result.TrySetResult("ready");
    playback.Failed += detail => result.TrySetResult("failed: " + detail);
    var watch = Stopwatch.StartNew();
    playback.Open();
    var finished = await Task.WhenAny(result.Task, Task.Delay(TimeSpan.FromSeconds(10)));
    var outcome = finished == result.Task ? result.Task.Result : "nothing after 10 s (the app's 10 s watchdog reports it)";
    Check(!outcome.StartsWith("ready", StringComparison.Ordinal), $"{outcome} after {watch.ElapsedMilliseconds} ms");
    playback.Dispose();
}

// Hardware decoding that gives no picture in time: the same file opens again in software.
{
    Line("\n== fallback (hardware gives no picture in time)");
    VideoPlayback.HardwareFirstFrameLimit = TimeSpan.FromMilliseconds(1);
    using var playback = await OpenAsync(Path.Combine(clips, "h264-1080p30.mp4"), hardware: true, TimeSpan.FromSeconds(15));
    VideoPlayback.HardwareFirstFrameLimit = TimeSpan.FromSeconds(4);
    Check(playback is { UsesHardwareDecoding: false }, $"software decoding took over: {playback?.FailureDetail}");
    if (playback is not null)
    {
        CleanFrame(playback, "first picture after the fallback");
    }
}

// The WPF picture (VideoSurface) shows exactly the decoded picture, on a dispatcher thread.
{
    Line("\n== WPF surface");
    string? outcome = null;
    var thread = new Thread(() =>
    {
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(dispatcher));
        var playback = new VideoPlayback(Path.Combine(clips, "h264-1080p30.mp4"));
        var surface = new VideoSurface(playback);
        playback.Ready += () =>
        {
            // Let the copy queued by the first picture run, then compare.
            dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () =>
            {
                var bitmap = surface.Bitmap;
                var decoded = playback.CopyFrameBytes();
                if (bitmap is null || decoded is null)
                {
                    outcome = "no bitmap";
                }
                else
                {
                    var shown = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                    bitmap.CopyPixels(shown, bitmap.PixelWidth * 4, 0);
                    var same = 0;
                    for (var i = 0; i < shown.Length; i += 4)
                    {
                        if (shown[i] == decoded[i] && shown[i + 1] == decoded[i + 1] && shown[i + 2] == decoded[i + 2])
                        {
                            same++;
                        }
                    }

                    outcome = $"{bitmap.PixelWidth}x{bitmap.PixelHeight}, {same * 4.0 / shown.Length:P1} of pixels identical; still frame: {(surface.Still() is { IsFrozen: true } ? "ok" : "missing")}";
                }

                playback.Dispose();
                dispatcher.InvokeShutdown();
            });
        };
        playback.Failed += detail => { outcome = "failed: " + detail; dispatcher.InvokeShutdown(); };
        playback.Open();
        System.Windows.Threading.Dispatcher.Run();
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join(TimeSpan.FromSeconds(20));
    Check(outcome is not null && outcome.Contains("100.0% of pixels identical", StringComparison.Ordinal) && outcome.EndsWith("still frame: ok", StringComparison.Ordinal), $"surface: {outcome ?? "timeout"}");
}

// Cancelling a conversion leaves no file.
{
    var output = Path.Combine(optimised, "cancelled.mp4");
    using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
    var failure = await VideoOptimizer.OptimizeAsync(ffmpeg, Path.Combine(clips, "h264-4k60-60M.mp4"), output, TimeSpan.FromSeconds(6), null, cancel.Token);
    Line("\n== cancel");
    Check(failure == "cancelled" && !File.Exists(output), $"cancel: {failure}, file left: {File.Exists(output)}");
}

Line($"\nRESULT: {(failures == 0 ? "PASS" : $"FAIL ({failures})")}");
File.WriteAllText(Path.Combine(work, "video-check.txt"), report.ToString());
return failures == 0 ? 0 : 1;

// Saves the picture at 1.5 s (software decoding) as a PNG to look at.
void SavePicture(string path, string png)
{
    using var playback = new VideoPlayback(path) { PreferHardware = false };
    var ready = new ManualResetEventSlim();
    playback.Ready += ready.Set;
    playback.Failed += _ => ready.Set();
    playback.Open();
    if (!ready.Wait(TimeSpan.FromSeconds(10)) || !playback.IsReady)
    {
        return;
    }

    playback.Play(withSound: false);
    Thread.Sleep(1500);
    var bytes = playback.CopyFrameBytes();
    if (bytes is null)
    {
        return;
    }

    var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(playback.Width, playback.Height, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, bytes, playback.Width * 4);
    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
    using var stream = File.Create(png);
    encoder.Save(stream);
    Line($"  picture saved: {png}");
}

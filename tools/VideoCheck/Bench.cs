using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MessageFlow.App.FreePages;
using MessageFlow.App.Video;

/// <summary>
/// 1.0.13 F4: the projector's own stage, full screen, as in a service. Measures the time from Play
/// to the first moving picture and the pictures missing on screen.
/// Usage: VideoCheck --bench (report file) (seconds per video) (videos...)
/// </summary>
internal static class Bench
{
    public static int Run(string report, int seconds, IReadOnlyList<string> videos)
    {
        var lines = new StringBuilder("file\tdecoding\tready ms\tplay to first picture ms\texpected\tdecoded\tshown\tmissing %\tlongest gap ms\tcpu %\r\n");
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            application.Startup += async (_, _) =>
            {
                // As in the app: a heavy video is measured through its easy copy ("--direct" measures the file itself).
                var direct = videos.Contains("--direct");
                var ffmpeg = VideoOptimizer.FindFfmpeg()!;
                using var stop = new CancellationTokenSource();
                string? heaviest = null;
                foreach (var file in videos.Where(video => video != "--direct"))
                {
                    if (int.TryParse(file, out var readAhead))
                    {
                        VideoPlayback.ReadAheadMilliseconds = readAhead;
                        lines.AppendLine($"# read ahead {readAhead} ms");
                        continue;
                    }

                    var video = file;
                    if (!direct && await VideoOptimizer.AssessAsync(file) is { } found && EasyVideoCopies.IsNeeded(found))
                    {
                        heaviest ??= file;
                        video = Path.Combine(Path.GetDirectoryName(report)!, Path.GetFileNameWithoutExtension(file) + ".easy.mp4");
                        var clock = Stopwatch.StartNew();
                        var failure = await VideoOptimizer.OptimizeAsync(ffmpeg, file, video, found.Duration, null, stop.Token);
                        lines.AppendLine(FormattableString.Invariant($"# {Path.GetFileName(file)}: {found.Duration.TotalSeconds:0} s of video converted in {clock.Elapsed.TotalSeconds:0} s, {failure ?? "ok"}"));
                    }

                    var line = await MeasureAsync(video, seconds);
                    Console.WriteLine(line);
                    lines.AppendLine(line);
                }

                if (heaviest is not null)
                {
                    // The worst moment: projecting while another video is being converted.
                    lines.AppendLine("# the next line: while another video is converted");
                    var conversion = VideoOptimizer.OptimizeAsync(ffmpeg, heaviest, report + ".mp4", TimeSpan.FromSeconds(15), null, stop.Token);
                    lines.AppendLine(await MeasureAsync(videos[^1], seconds));
                    stop.Cancel();
                    await conversion;
                }

                File.WriteAllText(report, lines.ToString());
                application.Shutdown();
            };
            application.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return 0;
    }

    private static async Task<string> MeasureAsync(string path, int seconds)
    {
        var assessment = await VideoOptimizer.AssessAsync(path);
        // The store looks for media in <root>\media: the file is linked there under its own name.
        var root = Path.Combine(Path.GetTempPath(), $"mf-bench-{Guid.NewGuid():N}");
        var store = new FreePageStore(root);
        Directory.CreateDirectory(store.MediaDirectory);
        var name = "bench" + Path.GetExtension(path);
        File.Copy(path, Path.Combine(store.MediaDirectory, name));
        var stage = new FreePageStage { IsLive = true, Store = store };
        var window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Topmost = true, Background = Brushes.Black, Content = stage };
        window.Show();
        var ready = new TaskCompletionSource<bool>();
        stage.VideoOpened += (_, _) => ready.TrySetResult(true);
        stage.VideoFailed += (_, _) => ready.TrySetResult(false);
        var watch = Stopwatch.StartNew();
        stage.Show(new FreePage { Kind = FreePageKind.Video, MediaFileName = name, VideoVolume = 0 });
        await Task.WhenAny(ready.Task, Task.Delay(15000));
        var readyAfter = watch.ElapsedMilliseconds;
        if (!ready.Task.IsCompletedSuccessfully || !ready.Task.Result)
        {
            window.Close();
            return $"{Path.GetFileName(path)}\tnot ready after {readyAfter} ms";
        }

        await Task.Delay(2500);
        var slot = VideoHub.Live!;
        int shown = 0, decoded = 0;
        double first = -1, last = 0, gap = 0;
        watch.Restart();
        slot.Playback.FrameDecoded += () => Interlocked.Increment(ref decoded);
        slot.Surface.Bitmap!.Changed += (_, _) =>
        {
            var now = watch.Elapsed.TotalMilliseconds;
            shown++;
            if (first < 0)
            {
                first = now;
            }
            else
            {
                gap = Math.Max(gap, now - last);
            }

            last = now;
        };
        var cpu = Process.GetCurrentProcess().TotalProcessorTime;
        watch.Restart();
        stage.Play();
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        var elapsed = watch.Elapsed;
        var used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / elapsed.TotalSeconds / Environment.ProcessorCount * 100;
        var (count, seen) = (shown, decoded);
        var expected = (assessment?.FramesPerSecond ?? 30) * Math.Max(0, (elapsed.TotalMilliseconds - first) / 1000);
        var hardware = slot.Playback.UsesHardwareDecoding;
        stage.Show(null);
        window.Close();
        await Task.Delay(1000);
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
        }

        return FormattableString.Invariant($"{Path.GetFileName(path)}\t{(hardware ? "hardware" : "software")}\t{readyAfter}\t{first:0}\t{expected:0}\t{seen}\t{count}\t{Math.Max(0, 100 - (count * 100 / Math.Max(1, expected))):0.0}\t{gap:0}\t{used:0}");
    }
}

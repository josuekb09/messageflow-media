using System.IO;
using MessageFlow.App.FreePages;
using MessageFlow.App.Video;

namespace MessageFlow.Tests;

/// <summary>1.0.13 phase 7: LibVLC video, "Ready" before projecting, "Optimise the video".</summary>
public sealed class VideoTests
{
    [Theory]
    [InlineData("h264", 1920, 1080, 30, 8, "")]
    [InlineData("h264", 1280, 720, 25, 3, "")]
    [InlineData("hevc", 1920, 1080, 30, 10, "Codec")]
    [InlineData("hevc", 3840, 2160, 59.94, 45, "Codec,FrameRate,Size,Bitrate")]
    [InlineData("h264", 1920, 1080, 60, 12, "FrameRate")]
    [InlineData("h264", 1080, 1920, 30, 10, "")] // portrait phone video, 1080 wide
    [InlineData("h264", 2160, 3840, 30, 10, "Size")]
    [InlineData("h264", 1920, 1080, 30, 25, "Bitrate")]
    [InlineData("VP90", 1920, 1080, 30, 5, "Codec")]
    [InlineData("av01", 1920, 1080, 30, 5, "Codec")]
    public void Difficult_files_are_recognised(string codec, int width, int height, double fps, double mbps, string expected)
    {
        var found = string.Join(",", VideoOptimizer.Difficulties(codec, width, height, fps, mbps));
        Assert.Equal(expected, found);
    }

    [Fact]
    public void The_conversion_is_h264_1080p_30fps_never_enlarged_with_aac_sound()
    {
        var arguments = VideoOptimizer.BuildArguments(@"C:\in\IMG_0001.MOV", @"C:\out\clip.mp4");
        var text = string.Join(" ", arguments);
        Assert.Contains("-c:v libx264", text);
        Assert.Contains("min(1920,iw)", text);
        Assert.Contains("min(1080,ih)", text);
        Assert.Contains("force_original_aspect_ratio=decrease", text);
        Assert.Contains("fps=30", text);
        Assert.Contains("format=yuv420p", text);
        Assert.Contains("-c:a aac", text);
        Assert.Contains("+faststart", text);
        Assert.Equal(@"C:\in\IMG_0001.MOV", arguments[arguments.ToList().IndexOf("-i") + 1]);
        Assert.Equal(@"C:\out\clip.mp4", arguments[^1]);
        // An optional sound track: a silent video still converts.
        Assert.Contains("0:a:0?", arguments);
    }

    [Fact]
    public void Iphone_hdr_colours_are_brought_back_and_plain_videos_are_not_touched()
    {
        Assert.True(VideoOptimizer.IsHdr("Video: hevc (Main 10), yuv420p10le(tv, bt2020nc/bt2020/arib-std-b67)"));
        Assert.True(VideoOptimizer.IsHdr("Video: hevc, yuv420p10le(tv, bt2020nc/bt2020/smpte2084)"));
        Assert.False(VideoOptimizer.IsHdr("Video: hevc (Main), yuv420p(tv, bt709)"));
        Assert.Contains("tonemap", string.Join(" ", VideoOptimizer.BuildArguments("a", "b", hdr: true)));
        Assert.DoesNotContain("tonemap", string.Join(" ", VideoOptimizer.BuildArguments("a", "b")));
    }

    [Theory]
    [InlineData("hevc", 1920, 1080, 30, 10, true)]
    [InlineData("h264", 3840, 2160, 30, 10, true)]
    [InlineData("h264", 1920, 1080, 30, 25, true)]
    [InlineData("h264", 1920, 1080, 60, 12, false)]
    [InlineData("h264", 1920, 1080, 30, 8, false)]
    public void Only_heavy_videos_get_an_easy_copy_by_themselves(string codec, int width, int height, double fps, double mbps, bool expected) =>
        Assert.Equal(expected, EasyVideoCopies.IsNeeded(new VideoAssessment(codec, width, height, fps, mbps, TimeSpan.FromSeconds(9), VideoOptimizer.Difficulties(codec, width, height, fps, mbps))));

    [Fact]
    public async Task The_easy_copy_is_projected_once_complete_and_the_original_is_kept()
    {
        var store = new FreePageStore(Path.Combine(Path.GetTempPath(), $"mf-easy-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(store.MediaDirectory);
        var page = new FreePage { Kind = FreePageKind.Video, MediaFileName = "clip.mov" };
        var original = store.MediaPath(page)!;
        File.WriteAllText(original, "original");
        Assert.Equal(original, store.VideoPath(page));

        var halfway = new TaskCompletionSource();
        var copies = new EasyVideoCopies(async (input, output, _, _, _) =>
        {
            File.WriteAllText(output, "copy of " + File.ReadAllText(input));
            await halfway.Task;
            return null;
        });
        var finished = new TaskCompletionSource<string?>();
        copies.Finished += (_, failure) => finished.TrySetResult(failure);
        copies.Start(original, FreePageStore.EasyCopyPath(original), TimeSpan.FromSeconds(1));
        Assert.Equal(original, store.VideoPath(page)); // half written: never projected
        Assert.NotNull(copies.ProgressOf(original));
        halfway.SetResult();
        Assert.Null(await finished.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal("copy of original", File.ReadAllText(store.VideoPath(page)!));
        Assert.Equal("original", File.ReadAllText(original));

        // Cleaning keeps both files of a page in use, and removes both of a deleted page.
        store.DeleteUnusedMedia(["clip.mov"]);
        Assert.Equal(2, Directory.GetFiles(store.MediaDirectory).Length);
        store.DeleteUnusedMedia([]);
        Assert.Empty(Directory.GetFiles(store.MediaDirectory));
        Directory.Delete(store.RootDirectory, recursive: true);
    }

    [Fact]
    public async Task A_cancelled_copy_leaves_no_file_and_the_next_one_goes_on()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"mf-easy-{Guid.NewGuid():N}")).FullName;
        string first = Path.Combine(folder, "a.mov"), second = Path.Combine(folder, "b.mov");
        File.WriteAllText(first, "a");
        File.WriteAllText(second, "b");
        var copies = new EasyVideoCopies(async (input, output, _, _, cancel) =>
        {
            File.WriteAllText(output, "x");
            try
            {
                await Task.Delay(input == first ? Timeout.Infinite : 1, cancel);
                return null;
            }
            catch (OperationCanceledException)
            {
                return "cancelled";
            }
        });
        var results = new List<string>();
        var both = new TaskCompletionSource();
        copies.Finished += (original, failure) =>
        {
            results.Add($"{Path.GetFileName(original)}:{failure ?? "done"}");
            if (results.Count == 2)
            {
                both.SetResult();
            }
        };
        copies.Start(first, FreePageStore.EasyCopyPath(first), TimeSpan.Zero);
        copies.Start(second, FreePageStore.EasyCopyPath(second), TimeSpan.Zero);
        copies.Cancel(first);
        await both.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(["a.mov:cancelled", "b.mov:done"], results);
        Assert.True(copies.WasStopped(first));
        Assert.Equal(["a.mov", "b.easy.mp4", "b.mov"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        Directory.Delete(folder, recursive: true);
    }

    [Theory]
    [InlineData("out_time_us=5000000", 0.5)]
    [InlineData("out_time_ms=2500000", 0.25)]
    [InlineData("out_time_us=99000000", 1.0)]
    [InlineData("progress=end", 1.0)]
    public void Conversion_progress_is_read_from_ffmpeg(string line, double expected)
    {
        Assert.Equal(expected, VideoOptimizer.ParseProgress(line, TimeSpan.FromSeconds(10))!.Value, 3);
    }

    [Theory]
    [InlineData("frame=120")]
    [InlineData("out_time_us=N/A")]
    [InlineData("")]
    [InlineData(null)]
    public void Other_ffmpeg_lines_are_not_progress(string? line)
    {
        Assert.Null(VideoOptimizer.ParseProgress(line, TimeSpan.FromSeconds(10)));
    }

    [Theory]
    [InlineData(1920, 1080, 1920, 1080)]
    [InlineData(3840, 2160, 1920, 1080)]
    [InlineData(1080, 1920, 608, 1080)]
    [InlineData(1280, 720, 1280, 720)]
    [InlineData(4096, 1716, 1920, 804)]
    [InlineData(0, 0, 1920, 1080)]
    public void Frames_are_at_most_1080p_with_even_sizes(int width, int height, int expectedWidth, int expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight), VideoFrameSize.Fit(width, height));
    }

    private static byte[] Frame(int width, int height, Func<int, int, (byte B, byte G, byte R)> colour)
    {
        var bytes = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (b, g, r) = colour(x, y);
                var i = ((y * width) + x) * 4;
                bytes[i] = b;
                bytes[i + 1] = g;
                bytes[i + 2] = r;
            }
        }

        return bytes;
    }

    [Fact]
    public void Green_and_grey_blocks_of_a_broken_decoder_are_found_and_a_real_picture_has_none()
    {
        var random = new Random(7);
        var noisy = Frame(320, 192, (_, _) => ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
        Assert.Equal(0, FrameCheck.FlatGreenShare(noisy, 320, 192));
        Assert.Equal(0, FrameCheck.FlatGreyShare(noisy, 320, 192));
        Assert.True(FrameCheck.FlatShare(noisy, 320, 192) < 0.01);

        // Bottom half lost: the zero YUV green of a broken hardware decoder.
        var broken = Frame(320, 192, (x, y) => y >= 96 ? ((byte)0, (byte)135, (byte)0) : ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
        Assert.InRange(FrameCheck.FlatGreenShare(broken, 320, 192), 0.45, 0.55);

        var grey = Frame(320, 192, (x, _) => x < 160 ? ((byte)128, (byte)128, (byte)128) : ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
        Assert.InRange(FrameCheck.FlatGreyShare(grey, 320, 192), 0.45, 0.55);
    }

    [Fact]
    public void The_projector_and_preview_share_one_decoder_and_no_MediaElement_is_left()
    {
        var root = NoHardCodedStringsTests.Root();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, @"src\MessageFlow.App"), "*.*", SearchOption.AllDirectories)
                     .Where(path => (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".xaml", StringComparison.Ordinal)) &&
                                    !path.Contains(@"\obj\", StringComparison.Ordinal) && !path.Contains(@"\bin\", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain("MediaElement", File.ReadAllText(file), StringComparison.Ordinal);
        }

        var stage = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\FreePages\FreePageStage.cs"));
        Assert.Contains("IsLive ? VideoHub.TakeForLive(path) : VideoHub.Find(path) ?? VideoHub.Prepare(path)", stage, StringComparison.Ordinal);

        var project = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\MessageFlow.App.csproj"));
        Assert.Contains("<VlcWindowsX86Enabled>false</VlcWindowsX86Enabled>", project, StringComparison.Ordinal);
    }
}

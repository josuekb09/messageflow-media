using System.IO;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace MessageFlow.App.Video;

/// <summary>
/// 1.0.13 phase 7: the one LibVLC instance of the process (x64 libraries in libvlc\win-x64).
/// Created on first use; a missing or broken LibVLC is reported, never a crash.
/// </summary>
public static class VlcRuntime
{
    private static readonly object Sync = new();
    private static LibVLC? shared;
    private static string? failure;

    /// <summary>Folder of libvlc.dll; null = next to the application (libvlc\win-x64).</summary>
    public static string? LibraryDirectory { get; set; }

    public static LibVLC? TryGet(out string? error)
    {
        lock (Sync)
        {
            if (shared is null && failure is null)
            {
                try
                {
                    if (!Environment.Is64BitProcess)
                    {
                        throw new PlatformNotSupportedException("MessageFlow plays videos in 64-bit Windows only.");
                    }

                    LibVLCSharp.Shared.Core.Initialize(LibraryDirectory ?? Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64"));
                    shared = new LibVLC("--no-video-title-show", "--no-osd", "--no-snapshot-preview", "--quiet", "--no-lua", "--swscale-mode=0");
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                }
            }

            error = failure;
            return shared;
        }
    }
}

/// <summary>Frame size given to the projector: never wider than 1920x1080, even dimensions.</summary>
public static class VideoFrameSize
{
    public const int MaxWidth = 1920;
    public const int MaxHeight = 1080;

    public static (int Width, int Height) Fit(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return (MaxWidth, MaxHeight);
        }

        var scale = Math.Min(1.0, Math.Min((double)MaxWidth / width, (double)MaxHeight / height));
        var w = Math.Max(2, (int)Math.Round(width * scale) & ~1);
        var h = Math.Max(2, (int)Math.Round(height * scale) & ~1);
        return (w, h);
    }
}

/// <summary>
/// One video decoded by LibVLC into memory (32-bit BGRX frames, at most 1080p). It opens muted
/// and stops on its first picture ("ready", buffered); <see cref="Play"/> starts it. Hardware
/// decoding is tried first; when it fails, shows no picture within a few seconds, or gives a
/// first picture made of flat green blocks, the file is opened again with software decoding.
/// Events come back on the thread that created the playback (the WPF dispatcher in the app).
/// </summary>
public sealed class VideoPlayback : IDisposable
{
    public static TimeSpan HardwareFirstFrameLimit { get; set; } = TimeSpan.FromSeconds(4);

    /// <summary>F4: 1.5 s read ahead, for a slow disk or USB key. It costs nothing at Play: the video is preloaded.</summary>
    public static int ReadAheadMilliseconds { get; set; } = 1500;

    private readonly SynchronizationContext? context;
    private Decoder? decoder;
    private bool ready;
    private bool failed;
    private bool disposed;
    private bool loop;
    private bool live;
    private double volume = 0.8;
    private Timer? hardwareWatchdog;

    public VideoPlayback(string path)
    {
        Path = path;
        context = SynchronizationContext.Current;
    }

    public string Path { get; }

    /// <summary>False after the fallback: the picture is decoded by the processor.</summary>
    public bool UsesHardwareDecoding { get; private set; } = true;

    public int Width => decoder?.Width ?? 0;

    public int Height => decoder?.Height ?? 0;

    public bool IsReady => ready;

    public bool HasFailed => failed;

    /// <summary>Why the file failed, or why software decoding is used.</summary>
    public string? FailureDetail { get; private set; }

    /// <summary>First picture buffered: it can be projected with no black start.</summary>
    public event Action? Ready;

    /// <summary>Raised once when the file cannot be played at all (also in software).</summary>
    public event Action<string>? Failed;

    /// <summary>The frame size is known (raised before the first frame, and again after a fallback).</summary>
    public event Action? FormatChanged;

    /// <summary>A new picture is in memory. Raised on the decoder thread: copy with <see cref="CopyFrame"/>.</summary>
    public event Action? FrameDecoded;

    public TimeSpan Position => TimeSpan.FromMilliseconds(Math.Max(0, Safe(TimeReader)));

    public TimeSpan Duration => TimeSpan.FromMilliseconds(Math.Max(0, Safe(LengthReader)));

    public bool IsPlaying => Safe(PlayingReader) == 1;

    /// <summary>False: software decoding from the start (checks and tests).</summary>
    public bool PreferHardware { get; init; } = true;

    public void Open() => Open(hardware: PreferHardware);

    /// <summary>Starts playing with sound (projector) or silent (tests).</summary>
    public void Play(bool withSound = true)
    {
        live = withSound;
        firstPictureAfterPlay = null;
        sincePlay.Restart();
        Run(player =>
        {
            player.Mute = !live;
            player.Volume = (int)Math.Round(volume * 100);
            if (player.State is VLCState.Ended or VLCState.Stopped)
            {
                player.Stop();
                player.Play();
            }
            else
            {
                player.SetPause(false);
            }
        });
    }

    /// <summary>Time from the last Play to the first new picture; null before it.</summary>
    public TimeSpan? FirstPictureAfterPlay => firstPictureAfterPlay;

    private TimeSpan? firstPictureAfterPlay;
    private int pictures;
    private readonly System.Diagnostics.Stopwatch sincePlay = new();

    /// <summary>For the log: how smoothly the video played on this PC; empty when it never did.</summary>
    public string Describe()
    {
        var lost = decoder?.LostPictures() ?? 0;
        return firstPictureAfterPlay is { } first
            ? FormattableString.Invariant($"{Width}x{Height} {(UsesHardwareDecoding ? "hardware" : "software")}, first picture {first.TotalMilliseconds:0} ms after Play, {pictures} pictures in {Position.TotalSeconds:0.0} s, {lost} lost")
            : string.Empty;
    }

    public void Pause() => Run(player => player.SetPause(true));

    public void Seek(TimeSpan position)
    {
        var milliseconds = (long)Math.Max(0, position.TotalMilliseconds);
        Run(player => player.Time = milliseconds);
    }

    public void SetVolume(double value)
    {
        volume = Math.Clamp(value, 0, 1);
        Run(player => player.Volume = (int)Math.Round(volume * 100));
    }

    public void SetLoop(bool value) => loop = value;

    /// <summary>Copies the last picture (BGRX, <see cref="Width"/> x <see cref="Height"/>). False before the first one.</summary>
    public bool CopyFrame(IntPtr destination, int destinationStride, int destinationBytes) =>
        decoder?.CopyFrame(destination, destinationStride, destinationBytes) == true;

    public byte[]? CopyFrameBytes() => decoder?.CopyFrameBytes();

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        hardwareWatchdog?.Dispose();
        decoder?.Release();
        decoder = null;
    }

    private void Open(bool hardware)
    {
        var libVlc = VlcRuntime.TryGet(out var error);
        if (libVlc is null)
        {
            Fail(error ?? "LibVLC could not start.");
            return;
        }

        if (!File.Exists(Path))
        {
            Fail("file not found");
            return;
        }

        UsesHardwareDecoding = hardware;
        var current = new Decoder(this, hardware);
        decoder = current;
        var muted = !live;
        var startVolume = live ? (int)Math.Round(volume * 100) : 0;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                current.Start(libVlc, Path, muted, startVolume);
            }
            catch (Exception ex)
            {
                OnDecoderError(current, ex.Message);
            }
        });

        if (hardware)
        {
            hardwareWatchdog?.Dispose();
            hardwareWatchdog = new Timer(_ =>
            {
                if (!current.FirstFrameSeen && ReferenceEquals(current, decoder) && !disposed)
                {
                    Post(() => FallBackToSoftware(current, "no picture from hardware decoding"));
                }
            }, null, HardwareFirstFrameLimit, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnFirstFrame(Decoder current)
    {
        if (!ReferenceEquals(current, decoder) || disposed)
        {
            return;
        }

        hardwareWatchdog?.Dispose();
        if (current.Hardware && current.CopyFrameBytes() is { } frame && FrameCheck.FlatGreenShare(frame, current.Width, current.Height) > 0.2)
        {
            Post(() => FallBackToSoftware(current, "green blocks in the first hardware picture"));
            return;
        }

        if (!ready && !live)
        {
            // Buffered: stop on this first picture until the operator projects it.
            current.Run(player => player.SetPause(true));
        }

        Post(() =>
        {
            if (!ready && ReferenceEquals(current, decoder) && !disposed)
            {
                ready = true;
                Ready?.Invoke();
            }
        });
    }

    private void OnDecoderError(Decoder current, string detail) =>
        Post(() =>
        {
            if (!ReferenceEquals(current, decoder) || disposed)
            {
                return;
            }

            if (current.Hardware && !current.FirstFrameSeen)
            {
                FallBackToSoftware(current, detail);
                return;
            }

            Fail(detail);
        });

    private void FallBackToSoftware(Decoder current, string reason)
    {
        if (!ReferenceEquals(current, decoder) || disposed || failed || !current.Hardware)
        {
            return;
        }

        FailureDetail = $"hardware decoding: {reason}; software decoding used";
        current.Release();
        decoder = null;
        Open(hardware: false);
    }

    private void OnEnded(Decoder current)
    {
        if (!ReferenceEquals(current, decoder) || disposed)
        {
            return;
        }

        if (!current.FirstFrameSeen)
        {
            OnDecoderError(current, "the file ended before its first picture");
            return;
        }

        if (loop)
        {
            current.Run(player =>
            {
                player.Stop();
                player.Play();
            });
        }
    }

    private void Fail(string detail)
    {
        if (failed)
        {
            return;
        }

        failed = true;
        FailureDetail = detail;
        Post(() => Failed?.Invoke(detail));
    }

    private void Run(Action<MediaPlayer> action)
    {
        if (!disposed)
        {
            decoder?.Run(action);
        }
    }

    private long Safe(Func<MediaPlayer, long> read)
    {
        try
        {
            return decoder?.Read(read) ?? 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private void Post(Action action)
    {
        if (context is null)
        {
            ThreadPool.QueueUserWorkItem(_ => action());
        }
        else
        {
            context.Post(_ => action(), null);
        }
    }

    /// <summary>
    /// One LibVLC player and its own two frame buffers (one is written while the other is read);
    /// a fallback makes a new one. The buffers live until the player is stopped and disposed.
    /// </summary>
    private sealed class Decoder
    {
        private const int MaxBytes = VideoFrameSize.MaxWidth * VideoFrameSize.MaxHeight * 4;

        private readonly VideoPlayback owner;
        private readonly object frameSync = new();
        private readonly object commandSync = new();
        private readonly IntPtr[] buffers = new IntPtr[2];
        private Media? media;
        private MediaPlayer? player;
        private int latest = -1;
        private int visibleWidth;
        private int visibleHeight;
        private long lastTime;
        private long lastLength;
        private bool lastPlaying;
        private volatile bool released;

        public Decoder(VideoPlayback owner, bool hardware)
        {
            this.owner = owner;
            Hardware = hardware;
        }

        public bool Hardware { get; }

        public int Width { get; private set; }

        public int Height { get; private set; }

        public bool FirstFrameSeen { get; private set; }

        /// <summary>Runs on the thread pool: reads the visible size, then starts the player.</summary>
        public void Start(LibVLC libVlc, string path, bool muted, int volume)
        {
            lock (commandSync)
            {
                if (released)
                {
                    return;
                }

                buffers[0] = Marshal.AllocHGlobal(MaxBytes);
                buffers[1] = Marshal.AllocHGlobal(MaxBytes);
                media = new Media(libVlc, path, FromType.FromPath);
                media.AddOption(Hardware ? ":avcodec-hw=any" : ":avcodec-hw=none");
                media.AddOption(":no-sub-autodetect-file");
                media.AddOption($":file-caching={ReadAheadMilliseconds}");
                try
                {
                    // The decoder reports its coded size (1088 lines for 1080p): the visible size comes from the file.
                    if (media.Parse(MediaParseOptions.ParseLocal, 5000).GetAwaiter().GetResult() == MediaParsedStatus.Done &&
                        media.Tracks.FirstOrDefault(track => track.TrackType == TrackType.Video) is { TrackType: TrackType.Video } track)
                    {
                        visibleWidth = (int)track.Data.Video.Width;
                        visibleHeight = (int)track.Data.Video.Height;
                    }
                }
                catch (Exception)
                {
                }

                player = new MediaPlayer(media) { Mute = muted, Volume = volume };
                player.SetVideoFormatCallbacks(FormatCallback, null);
                player.SetVideoCallbacks(LockCallback, null, DisplayCallback);
                player.EncounteredError += (_, _) => owner.OnDecoderError(this, "LibVLC could not decode the file");
                player.EndReached += (_, _) => ThreadPool.QueueUserWorkItem(_ => owner.OnEnded(this));
                if (!player.Play())
                {
                    owner.OnDecoderError(this, "LibVLC refused the file");
                }
            }
        }

        /// <summary>LibVLC must never be called from inside its own events: always from the pool.</summary>
        public void Run(Action<MediaPlayer> action)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (commandSync)
                {
                    if (released || player is null)
                    {
                        return;
                    }

                    try
                    {
                        action(player);
                    }
                    catch (Exception)
                    {
                        // A command on a player being closed is simply dropped.
                    }
                }
            });
        }

        /// <summary>Position, length, playing: read without waiting for a command in progress.</summary>
        public long Read(Func<MediaPlayer, long> read)
        {
            if (!Monitor.TryEnter(commandSync))
            {
                return read == TimeReader ? lastTime : read == LengthReader ? lastLength : lastPlaying ? 1 : 0;
            }

            try
            {
                if (released || player is null)
                {
                    return 0;
                }

                lastTime = player.Time;
                lastLength = player.Length;
                lastPlaying = player.IsPlaying;
                return read(player);
            }
            finally
            {
                Monitor.Exit(commandSync);
            }
        }

        /// <summary>LibVLC's own count of pictures that came too late to be shown.</summary>
        public int LostPictures()
        {
            if (!Monitor.TryEnter(commandSync, 200))
            {
                return 0;
            }

            try
            {
                return released || media is null ? 0 : media.Statistics.LostPictures;
            }
            finally
            {
                Monitor.Exit(commandSync);
            }
        }

        public bool CopyFrame(IntPtr destination, int destinationStride, int destinationBytes)
        {
            lock (frameSync)
            {
                if (latest < 0 || !FirstFrameSeen || destinationStride < Width * 4 || destinationBytes < destinationStride * Height)
                {
                    return false;
                }

                unsafe
                {
                    var source = (byte*)buffers[latest];
                    for (var row = 0; row < Height; row++)
                    {
                        Buffer.MemoryCopy(source + (row * Width * 4), (byte*)destination + (row * destinationStride), destinationStride, Width * 4);
                    }
                }

                return true;
            }
        }

        public byte[]? CopyFrameBytes()
        {
            lock (frameSync)
            {
                if (latest < 0 || !FirstFrameSeen)
                {
                    return null;
                }

                var bytes = new byte[Width * Height * 4];
                Marshal.Copy(buffers[latest], bytes, 0, bytes.Length);
                return bytes;
            }
        }

        public void Release()
        {
            released = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (commandSync)
                {
                    try
                    {
                        player?.Stop();
                        player?.Dispose();
                        media?.Dispose();
                    }
                    catch (Exception)
                    {
                    }

                    player = null;
                    media = null;

                    // Freed only once LibVLC can no longer write into them.
                    lock (frameSync)
                    {
                        latest = -1;
                        for (var i = 0; i < buffers.Length; i++)
                        {
                            if (buffers[i] != IntPtr.Zero)
                            {
                                Marshal.FreeHGlobal(buffers[i]);
                                buffers[i] = IntPtr.Zero;
                            }
                        }
                    }
                }
            });
        }

        private uint FormatCallback(ref IntPtr opaque, IntPtr chroma, ref uint codedWidth, ref uint codedHeight, ref uint pitches, ref uint lines)
        {
            int sourceWidth = (int)codedWidth, sourceHeight = (int)codedHeight;
            if (visibleWidth > 0 && visibleHeight > 0)
            {
                // Same orientation as what the decoder gives (a rotated phone video is turned by LibVLC).
                var (w0, h0) = (sourceWidth >= sourceHeight) == (visibleWidth >= visibleHeight)
                    ? (visibleWidth, visibleHeight)
                    : (visibleHeight, visibleWidth);
                sourceWidth = Math.Min(sourceWidth, w0);
                sourceHeight = Math.Min(sourceHeight, h0);
            }

            var (w, h) = VideoFrameSize.Fit(sourceWidth, sourceHeight);
            Marshal.Copy("RV32"u8.ToArray(), 0, chroma, 4);
            codedWidth = (uint)w;
            codedHeight = (uint)h;
            pitches = (uint)(w * 4);
            lines = (uint)h;
            lock (frameSync)
            {
                Width = w;
                Height = h;
                FirstFrameSeen = false;
                latest = -1;
            }

            owner.Post(() =>
            {
                if (ReferenceEquals(this, owner.decoder))
                {
                    owner.FormatChanged?.Invoke();
                }
            });
            return 1;
        }

        private IntPtr LockCallback(IntPtr opaque, IntPtr planes)
        {
            int index;
            lock (frameSync)
            {
                // Write into the buffer that is not the last finished picture.
                index = latest == 0 ? 1 : 0;
            }

            Marshal.WriteIntPtr(planes, buffers[index]);
            return new IntPtr(index + 1);
        }

        private void DisplayCallback(IntPtr opaque, IntPtr picture)
        {
            var index = (int)picture - 1;
            if (index is < 0 or > 1)
            {
                return;
            }

            var first = false;
            lock (frameSync)
            {
                latest = index;
                if (!FirstFrameSeen)
                {
                    FirstFrameSeen = true;
                    first = true;
                }
            }

            if (first)
            {
                ThreadPool.QueueUserWorkItem(_ => owner.OnFirstFrame(this));
            }

            if (ReferenceEquals(this, owner.decoder))
            {
                owner.pictures++;
                if (owner.firstPictureAfterPlay is null && owner.sincePlay.IsRunning)
                {
                    owner.firstPictureAfterPlay = owner.sincePlay.Elapsed;
                }

                owner.FrameDecoded?.Invoke();
            }
        }
    }

    private static readonly Func<MediaPlayer, long> TimeReader = player => player.Time;
    private static readonly Func<MediaPlayer, long> LengthReader = player => player.Length;
    private static readonly Func<MediaPlayer, long> PlayingReader = player => player.IsPlaying ? 1 : 0;
}

/// <summary>Picture checks used by the hardware fallback and the video tests.</summary>
public static class FrameCheck
{
    /// <summary>
    /// Share of 16x16 blocks that are one flat colour close to the green (0, 135, 0) a broken
    /// decoder gives for missing data. Real pictures (and the noisy test clips) have almost none.
    /// </summary>
    public static double FlatGreenShare(byte[] bgrx, int width, int height) =>
        FlatShare(bgrx, width, height, (b, g, r) => g > 100 && r < 40 && b < 40);

    /// <summary>Share of flat grey 16x16 blocks (lost slices on some decoders).</summary>
    public static double FlatGreyShare(byte[] bgrx, int width, int height) =>
        FlatShare(bgrx, width, height, (b, g, r) => Math.Abs(r - 128) < 12 && Math.Abs(g - 128) < 12 && Math.Abs(b - 128) < 12);

    /// <summary>Share of 16x16 blocks that are one flat colour (any colour).</summary>
    public static double FlatShare(byte[] bgrx, int width, int height) =>
        FlatShare(bgrx, width, height, (_, _, _) => true);

    private static double FlatShare(byte[] bgrx, int width, int height, Func<int, int, int, bool> colour)
    {
        if (width < 16 || height < 16 || bgrx.Length < width * height * 4)
        {
            return 0;
        }

        int blocks = 0, flat = 0;
        for (var by = 0; by + 16 <= height; by += 16)
        {
            for (var bx = 0; bx + 16 <= width; bx += 16)
            {
                blocks++;
                var first = ((by * width) + bx) * 4;
                int b0 = bgrx[first], g0 = bgrx[first + 1], r0 = bgrx[first + 2];
                if (!colour(b0, g0, r0))
                {
                    continue;
                }

                var isFlat = true;
                for (var y = by; y < by + 16 && isFlat; y += 3)
                {
                    for (var x = bx; x < bx + 16; x += 3)
                    {
                        var i = ((y * width) + x) * 4;
                        if (Math.Abs(bgrx[i] - b0) > 3 || Math.Abs(bgrx[i + 1] - g0) > 3 || Math.Abs(bgrx[i + 2] - r0) > 3)
                        {
                            isFlat = false;
                            break;
                        }
                    }
                }

                if (isFlat)
                {
                    flat++;
                }
            }
        }

        return blocks == 0 ? 0 : (double)flat / blocks;
    }
}

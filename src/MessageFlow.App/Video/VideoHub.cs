using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MessageFlow.App.Video;

/// <summary>Shows the pictures of a <see cref="VideoPlayback"/> in WPF (a WriteableBitmap, no native window).</summary>
public sealed class VideoSurface
{
    private readonly VideoPlayback playback;
    private readonly Dispatcher dispatcher;
    private int copyPending;

    public VideoSurface(VideoPlayback playback)
    {
        this.playback = playback;
        dispatcher = Dispatcher.CurrentDispatcher;
        playback.FormatChanged += CreateBitmap;
        playback.FrameDecoded += OnFrameDecoded;
    }

    /// <summary>Pictures copied to the screen (the log compares it with those decoded).</summary>
    public int PicturesDrawn { get; private set; }

    /// <summary>The live picture; replaced when the frame size changes.</summary>
    public WriteableBitmap? Bitmap { get; private set; }

    public event Action? BitmapChanged;

    /// <summary>A frozen copy of the current picture (the operator's still frame).</summary>
    public BitmapSource? Still()
    {
        if (Bitmap is null)
        {
            return null;
        }

        var still = new WriteableBitmap(Bitmap);
        still.Freeze();
        return still;
    }

    public void Detach()
    {
        playback.FormatChanged -= CreateBitmap;
        playback.FrameDecoded -= OnFrameDecoded;
    }

    private void CreateBitmap()
    {
        if (playback.Width <= 0 || playback.Height <= 0)
        {
            return;
        }

        if (Bitmap is null || Bitmap.PixelWidth != playback.Width || Bitmap.PixelHeight != playback.Height)
        {
            Bitmap = new WriteableBitmap(playback.Width, playback.Height, 96, 96, PixelFormats.Bgr32, null);
            BitmapChanged?.Invoke();
        }

        Copy();
    }

    private void OnFrameDecoded()
    {
        // One copy waits at a time: a slow screen skips pictures instead of queuing them.
        if (Interlocked.Exchange(ref copyPending, 1) == 0)
        {
            dispatcher.BeginInvoke(DispatcherPriority.Render, Copy);
        }
    }

    private void Copy()
    {
        Interlocked.Exchange(ref copyPending, 0);
        var bitmap = Bitmap;
        if (bitmap is null || bitmap.PixelWidth != playback.Width || bitmap.PixelHeight != playback.Height)
        {
            return;
        }

        bitmap.Lock();
        try
        {
            if (playback.CopyFrame(bitmap.BackBuffer, bitmap.BackBufferStride, bitmap.BackBufferStride * bitmap.PixelHeight))
            {
                PicturesDrawn++;
                bitmap.AddDirtyRect(new Int32Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));
            }
        }
        finally
        {
            bitmap.Unlock();
        }
    }
}

/// <summary>A decoded video and its picture.</summary>
public sealed record VideoSlot(VideoPlayback Playback, VideoSurface Surface)
{
    public string Path => Playback.Path;
}

/// <summary>
/// 1.0.13 phase 7: every video is decoded once. The operator selecting a video preloads it here
/// (first picture buffered, "Ready"); projecting it hands the same decoder to the projector, which
/// plays it with sound; the operator preview only shows still pictures of it. At most two videos
/// are open: the live one and the next one.
/// </summary>
public static class VideoHub
{
    private static VideoSlot? live;
    private static VideoSlot? next;

    public static VideoSlot? Live => live;

    /// <summary>The slot for this file, if it is open (live or preloaded).</summary>
    public static VideoSlot? Find(string? path) =>
        path is null ? null
        : SamePath(live?.Path, path) ? live
        : SamePath(next?.Path, path) ? next
        : null;

    /// <summary>Opens (preloads) the file unless it is already open.</summary>
    public static VideoSlot Prepare(string path)
    {
        if (Find(path) is { } open)
        {
            return open;
        }

        Close(next);
        next = Create(path);
        return next;
    }

    /// <summary>The projector takes the file: the preloaded decoder when there is one.</summary>
    public static VideoSlot TakeForLive(string path)
    {
        if (SamePath(live?.Path, path) && live is not null)
        {
            return live;
        }

        var slot = SamePath(next?.Path, path) && next is not null ? next : Create(path);
        if (ReferenceEquals(slot, next))
        {
            next = null;
        }

        Close(live);
        live = slot;
        return slot;
    }

    /// <summary>The projector no longer shows a video.</summary>
    public static void ReleaseLive()
    {
        Close(live);
        live = null;
    }

    /// <summary>The operator no longer has a video selected.</summary>
    public static void ReleaseNext()
    {
        Close(next);
        next = null;
    }

    /// <summary>
    /// The file to open for a page: the easy copy when it is ready, but never a second decoder
    /// for a video already on the projector (it keeps playing the file it started with).
    /// </summary>
    public static string? PathFor(FreePages.FreePageStore store, FreePages.FreePage page)
    {
        var original = store.MediaPath(page);
        return original is not null && SamePath(live?.Path, original) ? original : store.VideoPath(page);
    }

    private static VideoSlot Create(string path)
    {
        var playback = new VideoPlayback(path);
        var slot = new VideoSlot(playback, new VideoSurface(playback));
        playback.Open();
        return slot;
    }

    private static void Close(VideoSlot? slot)
    {
        if (slot is null)
        {
            return;
        }

        if (ReferenceEquals(slot, live) && slot.Playback.Describe() is { Length: > 0 } played)
        {
            App.LogStartupMessage($"Video on the projector: {System.IO.Path.GetFileName(slot.Path)}, {played}, {slot.Surface.PicturesDrawn} drawn.");
        }

        slot.Surface.Detach();
        slot.Playback.Dispose();
    }

    private static bool SamePath(string? a, string? b) =>
        a is not null && b is not null && string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}

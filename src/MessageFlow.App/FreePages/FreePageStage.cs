using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MessageFlow.App.FreePages;

/// <summary>What a stage's video player is doing, for the operator controls.</summary>
public sealed record FreePageVideoState(TimeSpan Position, TimeSpan Duration, bool IsPlaying, bool IsOpen);

/// <summary>
/// Draws one free page on a stage of a fixed logical size. The projector uses it at the size of
/// its window; the operator preview uses the very same control at the same size inside a Viewbox,
/// so the preview is the projector picture scaled down.
/// </summary>
public sealed class FreePageStage : Grid
{
    private readonly Border backgroundLayer = new();
    private readonly ContentControl decorationLayer = new() { IsHitTestVisible = false, Focusable = false };
    private readonly Image image = new();
    private readonly MediaElement video = new()
    {
        LoadedBehavior = MediaState.Manual,
        UnloadedBehavior = MediaState.Close,
        Stretch = Stretch.Uniform,
        ScrubbingEnabled = true
    };
    private readonly TextBlock text = new()
    {
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    private FreePage? page;
    private string? loadedVideoPath;
    private bool isPlaying;
    private int pageIndex;
    private FreeTextLayout? layout;

    public FreePageStage()
    {
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        Children.Add(backgroundLayer);
        Children.Add(decorationLayer);
        Children.Add(image);
        Children.Add(video);
        Children.Add(text);
        Background = Brushes.Black;
        backgroundLayer.Background = Brushes.Black;
        text.Foreground = Brushes.White;
        video.MediaOpened += (_, _) => VideoOpened?.Invoke(this, EventArgs.Empty);
        video.MediaFailed += (_, args) =>
        {
            loadedVideoPath = null;
            isPlaying = false;
            VideoFailed?.Invoke(this, args.ErrorException?.Message ?? string.Empty);
        };
        video.MediaEnded += (_, _) =>
        {
            if (page?.VideoLoop == true)
            {
                video.Position = TimeSpan.Zero;
                video.Play();
            }
            else
            {
                isPlaying = false;
                video.Pause();
            }
        };
        SizeChanged += (_, _) => Refresh();
    }

    /// <summary>Raised when a video file cannot be played (unsupported format, damaged file).</summary>
    public event EventHandler<string>? VideoFailed;

    public event EventHandler? VideoOpened;

    /// <summary>The projector plays sound; the preview is always silent.</summary>
    public bool IsLive { get; set; }

    public FreePageStore Store { get; set; } = FreePageStore.Default;

    /// <summary>Background of the page (black by default; themes replace it).</summary>
    public Brush StageBackground
    {
        get => backgroundLayer.Background;
        set => backgroundLayer.Background = value ?? Brushes.Black;
    }

    /// <summary>Decorative drawing above the background (theme motifs), never behind the text block.</summary>
    public object? Decoration
    {
        get => decorationLayer.Content;
        set => decorationLayer.Content = value;
    }

    public Brush TextBrush
    {
        get => text.Foreground;
        set => text.Foreground = value ?? Brushes.White;
    }

    public FontFamily TextFontFamily { get; set; } = new("Segoe UI");

    /// <summary>Text margins as shares of the stage size (left, top, right, bottom); null = defaults.</summary>
    public Thickness? MarginFractions { get; set; }

    public FreePage? Page => page;

    public int PageIndex => pageIndex;

    public int PageCount => layout?.Pages.Count ?? 1;

    public FreeTextLayout? TextLayout => layout;

    public MediaElement VideoElement => video;

    public void Show(FreePage? newPage)
    {
        var mediaChanged = !Equals(page?.MediaFileName, newPage?.MediaFileName) || page?.Kind != newPage?.Kind;
        page = newPage;
        pageIndex = 0;
        if (mediaChanged)
        {
            LoadMedia();
        }

        Refresh();
    }

    public bool ShowPage(int index)
    {
        if (layout is null || index < 0 || index >= layout.Pages.Count)
        {
            return false;
        }

        pageIndex = index;
        text.Text = DisplayText(index);
        return true;
    }

    public void Refresh()
    {
        image.Visibility = Visibility.Collapsed;
        video.Visibility = Visibility.Collapsed;
        text.Visibility = Visibility.Collapsed;
        layout = null;
        if (page is null || ActualWidth < 20 || ActualHeight < 20)
        {
            return;
        }

        switch (page.Kind)
        {
            case FreePageKind.Text:
                var margin = MarginFractions is { } fractions
                    ? new Thickness(fractions.Left * ActualWidth, fractions.Top * ActualHeight, fractions.Right * ActualWidth, fractions.Bottom * ActualHeight)
                    : (Thickness?)null;
                var weight = page.IsBold ? FontWeights.Bold : FontWeights.Normal;
                layout = FreeTextFitter.Fit(page.Text, ActualWidth, ActualHeight, TextFontFamily, weight, page.Alignment, page.SizeFactor, margin);
                pageIndex = Math.Clamp(pageIndex, 0, layout.Pages.Count - 1);
                text.FontFamily = TextFontFamily;
                text.FontWeight = weight;
                text.FontSize = layout.FontSize;
                text.LineHeight = layout.LineHeight;
                text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                text.TextAlignment = page.Alignment;
                text.Margin = new Thickness(layout.Margin.Left + 4, layout.Margin.Top + 4, layout.Margin.Right + 4, layout.Margin.Bottom + 4);
                text.Text = DisplayText(pageIndex);
                text.Visibility = Visibility.Visible;
                break;
            case FreePageKind.Image:
                image.Stretch = page.ImageMode == FreePageImageMode.Fill ? Stretch.UniformToFill : Stretch.Uniform;
                image.Visibility = image.Source is null ? Visibility.Collapsed : Visibility.Visible;
                break;
            case FreePageKind.Video:
                video.Stretch = page.ImageMode == FreePageImageMode.Fill ? Stretch.UniformToFill : Stretch.Uniform;
                video.Visibility = Visibility.Visible;
                video.IsMuted = !IsLive;
                video.Volume = Math.Clamp(page.VideoVolume, 0, 1);
                break;
        }
    }

    /// <summary>
    /// A page of a long text ends with the line break that leads to the next page; that break
    /// is not drawn (it would add an empty line). The words themselves are never changed.
    /// </summary>
    private string DisplayText(int index) =>
        layout!.Pages.Count > 1 ? layout.Pages[index].TrimEnd('\n') : layout.Pages[index];

    // ---- Video ----

    public void Play()
    {
        if (loadedVideoPath is null)
        {
            return;
        }

        video.Play();
        isPlaying = true;
    }

    public void Pause()
    {
        video.Pause();
        isPlaying = false;
    }

    public void Seek(TimeSpan position)
    {
        if (loadedVideoPath is not null)
        {
            video.Position = position < TimeSpan.Zero ? TimeSpan.Zero : position;
        }
    }

    public void SetVolume(double volume)
    {
        video.Volume = Math.Clamp(volume, 0, 1);
    }

    public void SetLoop(bool loop)
    {
        if (page is not null)
        {
            page = page with { VideoLoop = loop };
        }
    }

    public FreePageVideoState VideoState =>
        new(
            loadedVideoPath is null ? TimeSpan.Zero : video.Position,
            video.NaturalDuration.HasTimeSpan ? video.NaturalDuration.TimeSpan : TimeSpan.Zero,
            isPlaying,
            loadedVideoPath is not null);

    /// <summary>Stops and releases the video file (the projector and the preview never both decode it).</summary>
    public void CloseVideo()
    {
        video.Stop();
        video.Close();
        video.Source = null;
        loadedVideoPath = null;
        isPlaying = false;
    }

    private void LoadMedia()
    {
        image.Source = null;
        if (page?.Kind != FreePageKind.Video || loadedVideoPath != Store.MediaPath(page))
        {
            CloseVideo();
        }

        if (page is null || !page.HasMedia)
        {
            return;
        }

        var path = Store.MediaPath(page)!;
        if (!File.Exists(path))
        {
            return;
        }

        if (page.Kind == FreePageKind.Image)
        {
            image.Source = LoadImage(path);
        }
        else if (page.Kind == FreePageKind.Video && loadedVideoPath != path)
        {
            loadedVideoPath = path;
            video.Source = new Uri(path, UriKind.Absolute);
            video.IsMuted = !IsLive;
            video.Volume = Math.Clamp(page.VideoVolume, 0, 1);

            // Show the first picture without playing.
            video.Play();
            video.Pause();
            isPlaying = false;
        }
    }

    /// <summary>Loads a picture fully into memory so the file is never locked.</summary>
    public static BitmapSource? LoadImage(string path)
    {
        try
        {
            // A phone photo decodes to tens of megabytes: never decode wider than a 4K screen.
            int pixelWidth;
            using (var stream = File.OpenRead(path))
            {
                pixelWidth = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            if (pixelWidth > 3840)
            {
                bitmap.DecodePixelWidth = 3840;
            }

            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception ex)
        {
            App.LogStartupError($"Picture could not be opened: {path}", ex);
            return null;
        }
    }
}

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.Video;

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
    private readonly ThemeBackdrop backdrop = new();
    private readonly Image image = new();
    /// <summary>1.0.13: LibVLC pictures (live) or still pictures of them (operator preview).</summary>
    private readonly Image video = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock text = new()
    {
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>The optional reference: the page's title, top centre like every projected title.</summary>
    private readonly TextBlock reference = new()
    {
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };

    /// <summary>The reference at the top, the words centred in the height that is left.</summary>
    private readonly Grid words = new();

    private FreePage? page;
    private string? loadedVideoPath;
    private VideoSlot? slot;
    private int pageIndex;
    private FreeTextLayout? layout;

    public FreePageStage()
    {
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        ProjectionTextDrawing.Exact(text);
        ProjectionTextDrawing.Exact(reference);
        Children.Add(backdrop);
        Children.Add(image);
        Children.Add(video);
        words.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        words.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        SetRow(text, 1);
        words.Children.Add(reference);
        words.Children.Add(text);
        Children.Add(words);
        Background = Brushes.Black;
        text.Foreground = Brushes.White;
        reference.Foreground = Brushes.White;
        // Scaled by the graphics card: the slower "high quality" scaling is done by the processor for every picture.
        RenderOptions.SetBitmapScalingMode(video, BitmapScalingMode.Linear);
        SizeChanged += (_, _) => Refresh();
    }

    /// <summary>Raised when a video file cannot be played (unsupported format, damaged file).</summary>
    public event EventHandler<string>? VideoFailed;

    public event EventHandler? VideoOpened;

    /// <summary>
    /// The projector plays the video with sound; the preview never decodes its own copy, it shows
    /// still pictures of the same decoder (<see cref="RefreshStill"/>).
    /// </summary>
    public bool IsLive { get; set; }

    public FreePageStore Store { get; set; } = FreePageStore.Default;

    /// <summary>The page's theme; <see cref="ThemeLook.Default"/> is the plain black screen.</summary>
    public ThemeLook Look
    {
        get => backdrop.Look;
        set
        {
            backdrop.Apply(value ?? ThemeLook.Default);
            Refresh();
        }
    }

    /// <summary>Font of the default (plain black) page.</summary>
    public FontFamily TextFontFamily { get; set; } = new("Segoe UI");

    /// <summary>Text margins as shares of the stage size (left, top, right, bottom); null = defaults.</summary>
    public Thickness? MarginFractions { get; set; }

    public FreePage? Page => page;

    public int PageIndex => pageIndex;

    public int PageCount => layout?.Pages.Count ?? 1;

    public FreeTextLayout? TextLayout => layout;

    /// <summary>Where the reference and the words are drawn (stage coordinates), or null.</summary>
    public Rect? WordsArea => backdrop.TextArea;

    /// <summary>Where the theme drawings are, for checks.</summary>
    public IReadOnlyList<Rect> MotifBounds => backdrop.MotifBounds;

    /// <summary>First picture of the video buffered (or shown).</summary>
    public bool IsVideoReady => slot?.Playback.IsReady == true;

    /// <summary>Software decoding is used (hardware decoding failed for this file).</summary>
    public bool VideoUsesSoftwareDecoding => slot?.Playback is { IsReady: true, UsesHardwareDecoding: false };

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
        UpdateTextArea();
        return true;
    }

    public void Refresh()
    {
        image.Visibility = Visibility.Collapsed;
        video.Visibility = Visibility.Collapsed;
        words.Visibility = Visibility.Collapsed;
        backdrop.TextArea = null;
        layout = null;
        if (page is null || ActualWidth < 20 || ActualHeight < 20)
        {
            return;
        }

        switch (page.Kind)
        {
            case FreePageKind.Text:
                var look = backdrop.Look;
                var margin = MarginFractions is { } fractions
                    ? new Thickness(fractions.Left * ActualWidth, fractions.Top * ActualHeight, fractions.Right * ActualWidth, fractions.Bottom * ActualHeight)
                    : ReferenceEquals(look, ThemeLook.Default)
                        ? (Thickness?)null
                        : new Thickness(look.MarginPercent / 100 * ActualWidth, look.MarginPercent / 100 * ActualHeight, look.MarginPercent / 100 * ActualWidth, look.MarginPercent / 100 * ActualHeight);
                var weight = page.IsBold ? FontWeights.Bold : FontWeights.SemiBold;
                var fontFamily = ReferenceEquals(look, ThemeLook.Default) ? TextFontFamily : look.FontFamily;
                text.Foreground = look.TextBrush;
                reference.Foreground = look.TextBrush;
                layout = FitWithRoomForMotifs(look, margin, fontFamily, weight);
                pageIndex = Math.Clamp(pageIndex, 0, layout.Pages.Count - 1);
                text.FontFamily = fontFamily;

                text.FontWeight = weight;
                text.FontSize = layout.FontSize;
                text.LineHeight = layout.LineHeight;
                text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                text.TextAlignment = page.Alignment;

                if (page.HasReference)
                {
                    // Same face and colour as the words, always bold and centred, whatever the words are.
                    reference.Text = FreeTextFitter.NormalizeLineEndings(page.Reference.Trim());
                    reference.FontFamily = fontFamily;
                    reference.FontWeight = FontWeights.Bold;
                    reference.FontSize = layout.ReferenceFontSize;
                    reference.LineHeight = layout.ReferenceFontSize * FreeTextFitter.LineHeightFactor;
                    reference.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                    reference.TextAlignment = TextAlignment.Center;
                    reference.MaxWidth = layout.ReferenceWidth;
                    reference.Margin = new Thickness(0, 0, 0, layout.ReferenceGap);
                    reference.Visibility = Visibility.Visible;
                }
                else
                {
                    reference.Text = string.Empty;
                    reference.Visibility = Visibility.Collapsed;
                }

                words.Margin = new Thickness(layout.Margin.Left + 4, layout.Margin.Top + 4, layout.Margin.Right + 4, layout.Margin.Bottom + 4);
                text.Text = DisplayText(pageIndex);
                UpdateTextArea();
                words.Visibility = Visibility.Visible;
                break;
            case FreePageKind.Image:
                image.Stretch = page.ImageMode == FreePageImageMode.Fill ? Stretch.UniformToFill : Stretch.Uniform;
                image.Visibility = image.Source is null ? Visibility.Collapsed : Visibility.Visible;
                break;
            case FreePageKind.Video:
                video.Stretch = page.ImageMode == FreePageImageMode.Fill ? Stretch.UniformToFill : Stretch.Uniform;
                video.Visibility = Visibility.Visible;
                if (IsLive)
                {
                    slot?.Playback.SetVolume(page.VideoVolume);
                    slot?.Playback.SetLoop(page.VideoLoop);
                }

                break;
        }
    }

    /// <summary>
    /// Fits the text. With a theme drawing, the words leave the drawing its full size in the
    /// corners: either a band at the left and right or a band at the top and bottom is kept free,
    /// whichever leaves the words larger (fewer pages first). The words stay centred either way.
    /// </summary>
    private FreeTextLayout FitWithRoomForMotifs(ThemeLook look, Thickness? margin, FontFamily fontFamily, FontWeight weight)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        FreeTextLayout FitIn(Thickness? area) =>
            FreeTextFitter.Fit(page!.Text, width, height, fontFamily, weight, page.Alignment, page.SizeFactor, area, page.HasReference ? page.Reference.Trim() : null);

        if (look.Motif is null)
        {
            return FitIn(margin);
        }

        var basis = margin ?? FreeTextFitter.DefaultMargin(width, height);
        var band = ThemeBackdrop.MotifBand(look.Placement, width, height);
        var acrossBands = new Thickness(Math.Max(basis.Left, band), basis.Top, Math.Max(basis.Right, band), basis.Bottom);
        var downBands = new Thickness(basis.Left, Math.Max(basis.Top, band), basis.Right, Math.Max(basis.Bottom, band));
        var across = FitIn(acrossBands);
        var down = FitIn(downBands);
        if (across.Pages.Count != down.Pages.Count)
        {
            return across.Pages.Count < down.Pages.Count ? across : down;
        }

        return down.FontSize > across.FontSize ? down : across;
    }

    /// <summary>
    /// Tells the backdrop where the words really are (the widest line by the height of the
    /// reference, its space and the text, placed as the text is aligned and centred down), so
    /// theme drawings use the free corners and never pass behind them.
    /// </summary>
    private void UpdateTextArea()
    {
        if (layout is null)
        {
            backdrop.TextArea = null;
            return;
        }

        var left = words.Margin.Left;
        var top = words.Margin.Top;
        var width = Math.Max(0, ActualWidth - words.Margin.Left - words.Margin.Right);
        var height = Math.Max(0, ActualHeight - words.Margin.Top - words.Margin.Bottom);
        var (textWidth, textHeight) = Measure(text, width);
        var x = text.TextAlignment switch
        {
            TextAlignment.Left => left,
            TextAlignment.Right => left + width - textWidth,
            _ => left + ((width - textWidth) / 2)
        };
        var titleHeight = reference.Visibility == Visibility.Visible ? layout.ReferenceHeight + layout.ReferenceGap : 0;
        textHeight = Math.Min(height - titleHeight, textHeight);
        var area = new Rect(x, top + titleHeight + ((height - titleHeight - textHeight) / 2), textWidth, textHeight);
        if (titleHeight > 0)
        {
            var (referenceWidth, _) = Measure(reference, layout.ReferenceWidth);
            area.Union(new Rect(left + ((width - referenceWidth) / 2), top, referenceWidth, layout.ReferenceHeight));
        }

        backdrop.TextArea = area;
    }

    private static (double Width, double Height) Measure(TextBlock block, double width)
    {
        var probe = ProjectionTextDrawing.Exact(new TextBlock
        {
            Text = block.Text,
            FontFamily = block.FontFamily,
            FontWeight = block.FontWeight,
            FontSize = block.FontSize,
            LineHeight = block.LineHeight,
            LineStackingStrategy = block.LineStackingStrategy,
            TextAlignment = block.TextAlignment,
            TextWrapping = TextWrapping.Wrap
        });
        probe.Measure(new Size(width, double.PositiveInfinity));
        return (Math.Min(width, probe.DesiredSize.Width), probe.DesiredSize.Height);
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
        if (slot is null)
        {
            return;
        }

        slot.Playback.SetVolume(page?.VideoVolume ?? 0.8);
        slot.Playback.SetLoop(page?.VideoLoop == true);
        slot.Playback.Play(withSound: IsLive);
    }

    public void Pause() => slot?.Playback.Pause();

    public void Seek(TimeSpan position) => slot?.Playback.Seek(position < TimeSpan.Zero ? TimeSpan.Zero : position);

    public void SetVolume(double volume) => slot?.Playback.SetVolume(volume);

    public void SetLoop(bool loop)
    {
        if (page is not null)
        {
            page = page with { VideoLoop = loop };
        }

        slot?.Playback.SetLoop(loop);
    }

    public FreePageVideoState VideoState =>
        slot is null
            ? new(TimeSpan.Zero, TimeSpan.Zero, false, false)
            : new(slot.Playback.Position, slot.Playback.Duration, slot.Playback.IsPlaying, true);

    /// <summary>The operator preview takes a new still picture of the video (about once a second).</summary>
    public void RefreshStill()
    {
        if (!IsLive && slot is not null && video.Visibility == Visibility.Visible && slot.Surface.Still() is { } still)
        {
            video.Source = still;
        }
    }

    /// <summary>
    /// Stops showing the video. The projector also closes its decoder; the preview closes the
    /// preloaded one only when it is not the video on the projector.
    /// </summary>
    public void CloseVideo()
    {
        var closing = slot;
        DetachVideo();
        if (closing is null)
        {
            return;
        }

        if (IsLive && ReferenceEquals(VideoHub.Live, closing))
        {
            VideoHub.ReleaseLive();
        }
        else if (!IsLive && !ReferenceEquals(VideoHub.Live, closing))
        {
            VideoHub.ReleaseNext();
        }
    }

    /// <summary>Stops showing the video without closing its decoder (the projector is taking it).</summary>
    public void DetachVideo()
    {
        if (slot is not null)
        {
            slot.Playback.Ready -= OnVideoReady;
            slot.Playback.Failed -= OnVideoFailed;
            slot.Surface.BitmapChanged -= OnVideoBitmapChanged;
        }

        slot = null;
        loadedVideoPath = null;
        video.Source = null;
    }

    private void AttachVideo(string path)
    {
        DetachVideo();
        var opened = IsLive ? VideoHub.TakeForLive(path) : VideoHub.Find(path) ?? VideoHub.Prepare(path);
        slot = opened;
        loadedVideoPath = path;
        opened.Playback.Ready += OnVideoReady;
        opened.Playback.Failed += OnVideoFailed;
        opened.Surface.BitmapChanged += OnVideoBitmapChanged;
        OnVideoBitmapChanged();
        if (opened.Playback.HasFailed)
        {
            Dispatcher.BeginInvoke(() => OnVideoFailed(opened.Playback.FailureDetail ?? string.Empty));
        }
        else if (opened.Playback.IsReady)
        {
            Dispatcher.BeginInvoke(OnVideoReady);
        }
    }

    private void OnVideoBitmapChanged()
    {
        if (slot is null)
        {
            return;
        }

        video.Source = IsLive ? slot.Surface.Bitmap : slot.Surface.Still();
    }

    private void OnVideoReady()
    {
        if (slot is null)
        {
            return;
        }

        if (!IsLive)
        {
            video.Source = slot.Surface.Still();
        }

        VideoOpened?.Invoke(this, EventArgs.Empty);
    }

    private void OnVideoFailed(string detail)
    {
        var failedSlot = slot;
        DetachVideo();
        if (failedSlot is not null && IsLive && ReferenceEquals(VideoHub.Live, failedSlot))
        {
            VideoHub.ReleaseLive();
        }

        VideoFailed?.Invoke(this, detail);
    }

    /// <summary>The easy copy of the video is ready: the preview preloads it for the projector.</summary>
    public void ReloadVideo()
    {
        LoadMedia();
        Refresh();
    }

    private void LoadMedia()
    {
        image.Source = null;
        var path = page is null ? null : page.Kind == FreePageKind.Video ? VideoHub.PathFor(Store, page) : Store.MediaPath(page);
        if (page?.Kind != FreePageKind.Video || loadedVideoPath != path)
        {
            CloseVideo();
        }

        if (page is null || !page.HasMedia)
        {
            return;
        }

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
            AttachVideo(path);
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

using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.FreePages;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.Video;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Core.Localization;
using Forms = System.Windows.Forms;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace MessageFlow.App;

public partial class ProjectWindow : Window
{
    private static string ProjectionTestTitle => Localization.Loc.T("Msg_ProjectionTestTitle");
    private static string ProjectionTestText => Localization.Loc.T("Msg_ProjectionTestText");

    private readonly MainViewModel viewModel;
    private readonly bool isTestProjection;
    private readonly DispatcherTimer liveVideoWatchdog = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly List<string> projectionPages = [];
    private bool updateQueued;
    private int pendingFirstWord = -1;
    private bool startOnLastPage;
    private int currentPageIndex;
    private ChurchSlideStyle? slideStyle;

    public ProjectWindow(MainViewModel viewModel)
        : this(viewModel, isTestProjection: false)
    {
    }

    private ProjectWindow(MainViewModel viewModel, bool isTestProjection)
    {
        this.viewModel = viewModel;
        this.isTestProjection = isTestProjection;
        DataContext = viewModel;
        InitializeComponent();

        if (isTestProjection)
        {
            Title = ProjectionTestTitle;
            TitleTextBlock.Text = ProjectionTestTitle;
            ParagraphNumberTextBlock.Text = string.Empty;
        }

        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        viewModel.PreviousProjectionPageRequested += ShowPreviousProjectionPage;
        viewModel.NextProjectionPageRequested += ShowNextProjectionPage;
        LiveFreeStage.IsLive = !isTestProjection;
        LiveFreeStage.VideoFailed += (_, detail) =>
        {
            liveVideoWatchdog.Stop();
            viewModel.ReportFreePageVideoFailed(detail, live: !isTestProjection);
        };
        LiveFreeStage.VideoOpened += (_, _) => liveVideoWatchdog.Stop();
        liveVideoWatchdog.Tick += (_, _) =>
        {
            // Some damaged files never raise a failure: after 10 s without a picture the
            // projector goes back to what it showed before, as for a failure.
            liveVideoWatchdog.Stop();
            if (waitingVideo is not null || (viewModel.LiveFreePage is { Kind: FreePageKind.Video } && !LiveFreeStage.IsVideoReady))
            {
                viewModel.ReportFreePageVideoFailed("the video did not open within 10 s", live: !isTestProjection);
            }
        };
        if (!isTestProjection)
        {
            ProjectionThemeService.Instance.Changed += ThemeService_Changed;
            ProjectionRoot.LayoutUpdated += (_, _) => UpdateLibraryBackdropArea();
        }
    }

    private void ThemeService_Changed()
    {
        ApplyLibraryTheme();
        if (viewModel.LiveFreePage is { } page)
        {
            LiveFreeStage.Look = ThemeLook.Resolve(ProjectionThemeService.Instance.Find(page.ThemeId));
        }
    }

    /// <summary>
    /// Sermons, Bible and songs keep the default black screen unless the operator turned on a theme
    /// for them. Only the background, motifs and text colour change: the measured font and the
    /// auto-fit stay exactly as they are.
    /// </summary>
    private void ApplyLibraryTheme()
    {
        // A church-song slide may bring its own background and text colour (1.0.13 F5).
        var theme = SongSlideLook.ThemeOf(slideStyle);
        var slideBrush = SongSlideLook.TextBrush(slideStyle);
        if (theme is null)
        {
            LibraryBackdrop.Visibility = Visibility.Collapsed;
            ProjectionRoot.SetResourceReference(Panel.BackgroundProperty, "ProjectionBackgroundBrush");
            if (slideBrush is null)
            {
                Resources.Remove("ProjectionTextBrush");
            }
            else
            {
                Resources["ProjectionTextBrush"] = slideBrush;
            }

            Resources.Remove("ProjectionTitleBrush");
            Resources.Remove("ProjectionIndicatorBrush");
            return;
        }

        var look = ThemeLook.Resolve(theme);
        LibraryBackdrop.Apply(look);
        LibraryBackdrop.Visibility = Visibility.Visible;
        ProjectionRoot.Background = Brushes.Transparent;
        Resources["ProjectionTextBrush"] = slideBrush ?? look.TextBrush;
        Resources["ProjectionTitleBrush"] = look.TextBrush;
        Resources["ProjectionIndicatorBrush"] = look.TextBrush;
        UpdateLibraryBackdropArea();
    }

    /// <summary>Theme drawings keep out of every line of text actually shown (title, number, words, page).</summary>
    private void UpdateLibraryBackdropArea()
    {
        if (LibraryBackdrop.Visibility != Visibility.Visible || !ProjectionRoot.IsLoaded)
        {
            return;
        }

        Rect? union = null;
        foreach (var block in new[] { TitleTextBlock, ParagraphNumberTextBlock, ParagraphTextBlock, PageIndicatorTextBlock })
        {
            if (block.Visibility != Visibility.Visible || string.IsNullOrEmpty(block.Text) || block.ActualWidth <= 0)
            {
                continue;
            }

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
            probe.Measure(new Size(block.ActualWidth, double.PositiveInfinity));
            var width = Math.Min(block.ActualWidth, probe.DesiredSize.Width);
            var x = block.TextAlignment switch
            {
                TextAlignment.Left => 0,
                TextAlignment.Right => block.ActualWidth - width,
                _ => (block.ActualWidth - width) / 2
            };
            var bounds = block.TransformToAncestor(ProjectionOuter).TransformBounds(new Rect(x, 0, width, block.ActualHeight));
            union = union is { } current ? Rect.Union(current, bounds) : bounds;
        }

        LibraryBackdrop.TextArea = union ?? new Rect(ProjectionRoot.Margin.Left, ProjectionRoot.Margin.Top, ProjectionRoot.ActualWidth, ProjectionRoot.ActualHeight);
    }

    /// <summary>The stage that shows the live free page (the operator's video controls drive it).</summary>
    public FreePageStage FreeStage => LiveFreeStage;

    public static ProjectWindow CreateTestWindow(MainViewModel viewModel)
    {
        return new ProjectWindow(viewModel, isTestProjection: true);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        currentPageIndex = 0;
        UpdateProjectionLayout();
        if (!isTestProjection)
        {
            ApplyLibraryTheme();
            UpdateFreePageLayers();
        }
    }

    /// <summary>B, L and Esc for the black and logo screens; arrows page a long free text.</summary>
    private bool TryHandleFreePageKey(Key key)
    {
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return false;
        }

        switch (key)
        {
            case Key.B:
                viewModel.ToggleBlackScreen();
                return true;
            case Key.L:
                viewModel.ToggleLogoScreen();
                return true;
            case Key.Escape:
                return viewModel.ReturnFromProjectorOverlay();
        }

        if (viewModel.LiveFreePage is not { Kind: FreePageKind.Text } || viewModel.IsBlackScreen || viewModel.IsLogoScreen)
        {
            return false;
        }

        if (key is Key.Right or Key.Down or Key.Space or Key.PageDown)
        {
            LiveFreeStage.ShowPage(LiveFreeStage.PageIndex + 1);
            return true;
        }

        if (key is Key.Left or Key.Up or Key.Back or Key.PageUp)
        {
            LiveFreeStage.ShowPage(LiveFreeStage.PageIndex - 1);
            return true;
        }

        return false;
    }

    private string? shownLogoPath;

    /// <summary>A video waiting for its first picture before it replaces what the screen shows.</summary>
    private VideoSlot? waitingVideo;

    /// <summary>
    /// 1.0.13: a new video replaces the screen only once its first picture is decoded (no black
    /// start); until then the congregation keeps seeing what was there. True while waiting.
    /// </summary>
    private bool WaitForFirstPicture(FreePage? page)
    {
        if (page is not { Kind: FreePageKind.Video } || page.SameContent(LiveFreeStage.Page) ||
            VideoHub.PathFor(LiveFreeStage.Store, page) is not { } path || !File.Exists(path))
        {
            StopWaitingForVideo();
            return false;
        }

        var slot = VideoHub.Find(path) ?? VideoHub.Prepare(path);
        if (slot.Playback.IsReady || slot.Playback.HasFailed)
        {
            StopWaitingForVideo();
            return false;
        }

        if (!ReferenceEquals(waitingVideo, slot))
        {
            StopWaitingForVideo();
            waitingVideo = slot;
            slot.Playback.Ready += WaitingVideo_Changed;
            slot.Playback.Failed += WaitingVideo_Failed;
            liveVideoWatchdog.Stop();
            liveVideoWatchdog.Start();
        }

        return true;
    }

    private void WaitingVideo_Changed() => Dispatcher.BeginInvoke(UpdateFreePageLayers);

    private void WaitingVideo_Failed(string detail) => Dispatcher.BeginInvoke(UpdateFreePageLayers);

    private void StopWaitingForVideo()
    {
        if (waitingVideo is not null)
        {
            waitingVideo.Playback.Ready -= WaitingVideo_Changed;
            waitingVideo.Playback.Failed -= WaitingVideo_Failed;
            waitingVideo = null;
        }
    }

    private static readonly Duration VideoFade = new(TimeSpan.FromMilliseconds(300));

    /// <summary>F4: what the screen shows now fades away over the first picture of the video.</summary>
    private void FadeFromCurrentPicture()
    {
        if (ProjectionOuter.ActualWidth < 20 || ProjectionOuter.ActualHeight < 20 || OverlayLayer.Visibility == Visibility.Visible)
        {
            return;
        }

        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)Math.Ceiling(ProjectionOuter.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(ProjectionOuter.ActualHeight * dpi.DpiScaleY),
                dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            picture.Render(ProjectionOuter);
            picture.Freeze();
            var fade = new System.Windows.Media.Animation.DoubleAnimation(1, 0, VideoFade);
            fade.Completed += (_, _) =>
            {
                if (ReferenceEquals(FadeLayer.Source, picture))
                {
                    FadeLayer.Source = null;
                }
            };
            FadeLayer.Source = picture;
            FadeLayer.BeginAnimation(OpacityProperty, fade);
        }
        catch (Exception ex) when (ex is OutOfMemoryException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            // No fade: the video simply starts.
            FadeLayer.Source = null;
            App.LogStartupError("The fade before a video was skipped.", ex);
        }
    }

    private void UpdateFreePageLayers()
    {
        var page = viewModel.LiveFreePage;
        var waiting = WaitForFirstPicture(page);
        if (!waiting && (page is null ? LiveFreeStage.Page is not null : !page.SameContent(LiveFreeStage.Page)))
        {
            if (page?.ThemeId != LiveFreeStage.Page?.ThemeId || page is null)
            {
                LiveFreeStage.Look = ThemeLook.Resolve(ProjectionThemeService.Instance.Find(page?.ThemeId));
            }

            if (page is { Kind: FreePageKind.Video })
            {
                FadeFromCurrentPicture();
            }

            LiveFreeStage.Show(page);
            liveVideoWatchdog.Stop();
            if (page is { Kind: FreePageKind.Video } && !LiveFreeStage.IsVideoReady)
            {
                liveVideoWatchdog.Start();
            }
        }

        if (!waiting)
        {
            if (page is { Kind: FreePageKind.Video } && viewModel.TakeLiveVideoAutoPlay())
            {
                LiveFreeStage.Play();
            }

            LiveFreeStage.Visibility = page is null ? Visibility.Collapsed : Visibility.Visible;
            ProjectionRoot.Visibility = page is null ? Visibility.Visible : Visibility.Hidden;
        }

        var overlay = viewModel.ProjectorOverlayState;
        if (overlay == ProjectorOverlay.Logo)
        {
            var path = viewModel.HasChurchLogo ? viewModel.ChurchLogoPath : null;
            if (path != shownLogoPath)
            {
                LogoImage.Source = path is null ? null : FreePageStage.LoadImage(path);
                shownLogoPath = path;
            }
        }

        LogoImage.Visibility = overlay == ProjectorOverlay.Logo ? Visibility.Visible : Visibility.Collapsed;
        OverlayLayer.Visibility = overlay == ProjectorOverlay.None ? Visibility.Collapsed : Visibility.Visible;
        if (overlay != ProjectorOverlay.None && LiveFreeStage.VideoState.IsPlaying)
        {
            // A black or logo screen also silences a playing video; Play starts it again.
            LiveFreeStage.Pause();
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateProjectionLayout();
    }

    private void Window_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        UpdateProjectionLayout();
    }

    private void Window_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!isTestProjection && TryHandleFreePageKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control &&
            TryHandleProjectionTextSizeShortcut(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Right or Key.Down or Key.Space or Key.PageDown)
        {
            if (projectionPages.Count > 1 && currentPageIndex < projectionPages.Count - 1)
            {
                ShowNextProjectionPage();
            }
            else if (viewModel.NextParagraphCommand.CanExecute(null))
            {
                viewModel.NextParagraphCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        if (e.Key is Key.Left or Key.Up or Key.Back or Key.PageUp)
        {
            if (projectionPages.Count > 1 && currentPageIndex > 0)
            {
                ShowPreviousProjectionPage();
            }
            else if (viewModel.PreviousParagraphCommand.CanExecute(null))
            {
                viewModel.PreviousScreen.Mark(DateTime.UtcNow);
                viewModel.PreviousParagraphCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }
    }

    private bool TryHandleProjectionTextSizeShortcut(Key key)
    {
        var command = key switch
        {
            Key.Add or Key.OemPlus => viewModel.IncreaseProjectionTextSizeCommand,
            Key.Subtract or Key.OemMinus => viewModel.DecreaseProjectionTextSizeCommand,
            Key.D0 or Key.NumPad0 => viewModel.ResetProjectionTextSizeCommand,
            _ => null
        };

        if (command is null || !command.CanExecute(null))
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsFullscreen && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!isTestProjection &&
            (e.PropertyName == nameof(MainViewModel.LiveFreePage) ||
             e.PropertyName == nameof(MainViewModel.ProjectorOverlayState) ||
             e.PropertyName == nameof(MainViewModel.ChurchLogoPath)))
        {
            UpdateFreePageLayers();
            return;
        }

        if (e.PropertyName == nameof(MainViewModel.ActiveProjectionContent))
        {
            // Back from the first screen of a paragraph: open the previous one on its last screen
            // (the layout below clamps the index to the real number of screens).
            currentPageIndex = 0;
            startOnLastPage = viewModel.PreviousScreen.Consume(DateTime.UtcNow);
            QueueProjectionUpdate();
            return;
        }

        // A-, A+ and Auto are not listened to: they are for the next slide, never the one on screen.
    }

    private void UseSlideStyle(ChurchSlideStyle? style)
    {
        if (style != slideStyle)
        {
            slideStyle = style;
            ApplyLibraryTheme();
        }
    }

    // Normal priority: before WPF draws the next picture, so a new slide never appears first at the
    // size or with the words of the one before.
    private void QueueProjectionUpdate()
    {
        if (updateQueued)
        {
            return;
        }

        updateQueued = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            updateQueued = false;
            UpdateProjectionLayout();
        }), DispatcherPriority.Normal);
    }

    /// <summary>
    /// Lays the text out for the surface the congregation sees: the client area. In windowed mode the
    /// window's own size also counts the title bar and borders, which cut the last line at the bottom.
    /// </summary>
    private void UpdateProjectionLayout()
    {
        if (ProjectionOuter.ActualWidth > 50 && ProjectionOuter.ActualHeight > 50)
        {
            UpdateProjectionLayout(ProjectionOuter.ActualWidth, ProjectionOuter.ActualHeight);
            return;
        }

        var width = ActualWidth > 50 ? ActualWidth : Width;
        var height = ActualHeight > 50 ? ActualHeight : Height;
        if (WindowStyle != WindowStyle.None)
        {
            // Not laid out yet: leave room for the frame; the real size follows at once.
            width -= 2 * SystemParameters.ResizeFrameVerticalBorderWidth;
            height -= SystemParameters.WindowCaptionHeight + (2 * SystemParameters.ResizeFrameHorizontalBorderHeight);
        }

        UpdateProjectionLayout(width, height);
    }

    // At once, inside the same layout pass: no picture with the size of the previous area.
    private void ProjectionOuter_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateProjectionLayout();

    /// <summary>
    /// 1.0.14: the window opens or moves to another screen with nothing but its background...
    /// </summary>
    public void HideWhileMoving() => ProjectionOuter.Opacity = 0;

    /// <summary>...and shows the text once it has its final place, size and scaling.</summary>
    public void ShowInPlace()
    {
        UpdateLayout();
        UpdateProjectionLayout();
        UpdateLayout();
        ProjectionOuter.Opacity = 1;
    }

    /// <summary>
    /// Lays the projection out for a window of the given size, in device-independent units. The
    /// window passes its own size; the fit verifier passes projector sizes larger than its monitor.
    /// </summary>
    internal void UpdateProjectionLayout(double winWidth, double winHeight)
    {

        if (winWidth <= 100 || winHeight <= 100)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var dpiScaleX = Math.Max(1.0, dpi.DpiScaleX);
        var dpiScaleY = Math.Max(1.0, dpi.DpiScaleY);

        string title;
        string subtitle;
        string bodyText;
        ProjectionContentType contentType;
        var isTitleSlide = false;

        if (isTestProjection)
        {
            title = ProjectionTestTitle;
            subtitle = string.Empty;
            bodyText = ProjectionTestText;
            contentType = ProjectionContentType.Sermon;
        }
        else
        {
            var content = viewModel.ActiveProjectionContent;
            UseSlideStyle(content?.Style);
            if (content is null)
            {
                projectionPages.Clear();
                ParagraphTextBlock.Text = string.Empty;
                TitleTextBlock.Text = string.Empty;
                ParagraphNumberTextBlock.Text = string.Empty;
                PageIndicatorTextBlock.Text = string.Empty;
                PageIndicatorTextBlock.Visibility = Visibility.Collapsed;
                viewModel.ClearProjectionPageState();
                return;
            }

            contentType = content.ContentType;
            title = content.Title;
            subtitle = contentType == ProjectionContentType.Sermon ? viewModel.ProjectionParagraphNumber : string.Empty;
            bodyText = content.BodyText;
            isTitleSlide = content.IsTitleSlide;
        }

        var layout = ProjectionAutoFitEngine.CalculateLayout(
            contentType,
            title,
            subtitle,
            bodyText,
            winWidth,
            winHeight,
            dpiScaleX,
            dpiScaleY,
            viewModel.ProjectionFontScaleMultiplier,
            isTitleSlide,
            slideStyle?.Size ?? 1,
            SongSlideLook.Weight(slideStyle),
            slideStyle?.Italic == true);

        // The same frame for every kind of text: margins, a header band with the reference or
        // title line, the text block centred, and a page line only when there are pages.
        ProjectionRoot.Margin = layout.RootMargin;
        ProjectionRoot.RowDefinitions[0].Height = new GridLength(layout.HeaderBandHeight);
        ProjectionRoot.RowDefinitions[1].Height = new GridLength(0);
        ProjectionRoot.RowDefinitions[3].Height = new GridLength(layout.FooterBandHeight);
        TitleTextBlock.FontSize = layout.TitleFontSize;
        TitleTextBlock.LineHeight = layout.TitleLineHeight;
        TitleTextBlock.MaxWidth = layout.TitleWidth;
        TitleTextBlock.Text = layout.HeaderText;
        TitleTextBlock.Visibility = Visibility.Visible;
        TitleTextBlock.FontWeight = ProjectionAutoFitEngine.BodyWeight;
        ParagraphNumberTextBlock.Text = string.Empty;
        ParagraphNumberTextBlock.Visibility = Visibility.Collapsed;
        PageIndicatorTextBlock.FontSize = layout.IndicatorFontSize;

        // Apply pages
        projectionPages.Clear();
        projectionPages.AddRange(layout.Pages);
        if (pendingFirstWord >= 0)
        {
            currentPageIndex = PageContainingWord(pendingFirstWord);
            pendingFirstWord = -1;
        }

        if (startOnLastPage)
        {
            currentPageIndex = PreviousScreenRequest.StartPage(fromPrevious: true, projectionPages.Count);
            startOnLastPage = false;
        }

        currentPageIndex = Math.Clamp(currentPageIndex, 0, projectionPages.Count - 1);

        ParagraphTextBlock.FontSize = layout.FontSize;
        ParagraphTextBlock.LineHeight = layout.LineHeight;
        ParagraphTextBlock.Text = projectionPages[currentPageIndex];
        ParagraphTextBlock.TextAlignment = SongSlideLook.Alignment(slideStyle);
        ParagraphTextBlock.FontWeight = SongSlideLook.Weight(slideStyle);
        ParagraphTextBlock.FontStyle = slideStyle?.Italic == true ? FontStyles.Italic : FontStyles.Normal;
        KeepDrawnTextInside(layout);

        if (layout.IsPaginated && projectionPages.Count > 1)
        {
            PageIndicatorTextBlock.Visibility = Visibility.Visible;
            PageIndicatorTextBlock.Text = PageIndicatorText();
        }
        else
        {
            PageIndicatorTextBlock.Visibility = Visibility.Collapsed;
            PageIndicatorTextBlock.Text = string.Empty;
        }

        viewModel.ReportProjectionPageState(currentPageIndex, projectionPages.Count);
    }

    /// <summary>
    /// 1.0.14, last safety: the text block that will really be drawn is measured with every page. If
    /// anything (a style, a font of that computer) made it taller than its area, all the pages
    /// become smaller together until nothing is cut. Normally this changes nothing.
    /// </summary>
    private void KeepDrawnTextInside(ProjectionLayoutResult layout)
    {
        var shown = ParagraphTextBlock.Text;
        var size = layout.FontSize;
        foreach (var page in projectionPages)
        {
            ParagraphTextBlock.Text = page;
            while (true)
            {
                ParagraphTextBlock.Measure(new Size(layout.StageWidth, double.PositiveInfinity));
                if (ParagraphTextBlock.DesiredSize.Height <= layout.StageHeight + 0.5 || size <= 6)
                {
                    break;
                }

                size -= 0.5;
                ParagraphTextBlock.FontSize = size;
                ParagraphTextBlock.LineHeight = ProjectionAutoFitEngine.CalculateLineHeight(size, ProjectionContentType.Sermon);
            }
        }

        ParagraphTextBlock.Text = shown;
        ParagraphTextBlock.InvalidateMeasure();
        if (size < layout.FontSize)
        {
            App.LogStartupMessage($"Projection text made smaller to stay whole: {layout.FontSize:0.#} -> {size:0.#} px.");
        }
    }

    private void ShowNextProjectionPage()
    {
        if (isTestProjection)
        {
            return;
        }

        if (projectionPages.Count > 1 && currentPageIndex < projectionPages.Count - 1 &&
            TryShowPageAtAskedSize(currentPageIndex + 1))
        {
            return;
        }

        if (projectionPages.Count > 1 && currentPageIndex < projectionPages.Count - 1)
        {
            currentPageIndex++;
            ParagraphTextBlock.Text = projectionPages[currentPageIndex];
            PageIndicatorTextBlock.Text = PageIndicatorText();
            viewModel.ReportProjectionPageState(currentPageIndex, projectionPages.Count);
        }
    }

    // "Page 2 of 4" in the interface language, so the congregation reads it in its own language.
    private string PageIndicatorText() =>
        Localizer.Instance.Format("Projection_PageIndicator", currentPageIndex + 1, projectionPages.Count);

    private int PageContainingWord(int wordIndex)
    {
        var wordsBefore = 0;
        for (var i = 0; i < projectionPages.Count; i++)
        {
            wordsBefore += projectionPages[i].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            if (wordIndex < wordsBefore)
            {
                return i;
            }
        }

        return projectionPages.Count - 1;
    }

    private void ShowPreviousProjectionPage()
    {
        if (isTestProjection)
        {
            return;
        }

        if (projectionPages.Count > 1 && currentPageIndex > 0 &&
            TryShowPageAtAskedSize(currentPageIndex - 1))
        {
            return;
        }

        if (projectionPages.Count > 1 && currentPageIndex > 0)
        {
            currentPageIndex--;
            ParagraphTextBlock.Text = projectionPages[currentPageIndex];
            PageIndicatorTextBlock.Text = PageIndicatorText();
            viewModel.ReportProjectionPageState(currentPageIndex, projectionPages.Count);
        }
    }

    /// <summary>
    /// When the operator pressed A-, A+ or Auto since this page was shown, the next or previous
    /// page is the first at the new size. The pages are cut again at that size, so the page shown
    /// is the one that holds the first word of the page the operator asked for.
    /// </summary>
    private bool TryShowPageAtAskedSize(int requestedPageIndex)
    {
        var firstWord = projectionPages
            .Take(requestedPageIndex)
            .Sum(page => page.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
        if (!viewModel.TakeTextSizeForNextPage())
        {
            return false;
        }

        pendingFirstWord = firstWord;
        UpdateProjectionLayout();
        return true;
    }

    private bool IsFullscreen => WindowState == WindowState.Maximized;

    protected override void OnClosed(EventArgs e)
    {
        viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ProjectionThemeService.Instance.Changed -= ThemeService_Changed;
        liveVideoWatchdog.Stop();
        LiveFreeStage.CloseVideo();
        viewModel.PreviousProjectionPageRequested -= ShowPreviousProjectionPage;
        viewModel.NextProjectionPageRequested -= ShowNextProjectionPage;
        viewModel.ClearProjectionPageState();
        base.OnClosed(e);
    }

    private void ConfigureContentLayout()
    {
        var usesSingleScreenFit = !isTestProjection &&
                                  (viewModel.IsLiveBibleProjection || viewModel.IsLiveSongProjection);
        var usesSongLayout = !isTestProjection && viewModel.IsLiveSongProjection;

        TitleTextBlock.Text = usesSongLayout
            ? string.Empty
            : isTestProjection
                ? ProjectionTestTitle
                : viewModel.ActiveProjectionContent?.Title ?? string.Empty;
        TitleTextBlock.Visibility = usesSongLayout ? Visibility.Collapsed : Visibility.Visible;
        TitleTextBlock.FontWeight = usesSingleScreenFit ? FontWeights.Bold : FontWeights.SemiBold;
        TitleTextBlock.FontSize = usesSingleScreenFit ? 48 : 38;
        TitleTextBlock.MaxHeight = usesSingleScreenFit ? double.PositiveInfinity : 96;
        TitleTextBlock.Margin = usesSongLayout
            ? new Thickness(0)
            : usesSingleScreenFit
            ? new Thickness(0, 0, 0, 12)
            : new Thickness(0);

        ParagraphNumberTextBlock.Margin = usesSingleScreenFit
            ? new Thickness(0, 0, 0, 8)
            : new Thickness(0, 8, 0, 18);
        ParagraphNumberTextBlock.FontSize = usesSingleScreenFit ? 22 : 28;
        ParagraphNumberTextBlock.Visibility = usesSongLayout ||
                                              (usesSingleScreenFit &&
                                               string.IsNullOrWhiteSpace(viewModel.ProjectionParagraphNumber))
            ? Visibility.Collapsed
            : Visibility.Visible;

        ParagraphTextBlock.FontWeight = usesSingleScreenFit ? FontWeights.Bold : FontWeights.SemiBold;
        ParagraphTextBlock.TextWrapping = TextWrapping.Wrap;
        PageIndicatorTextBlock.Visibility = usesSingleScreenFit
            ? Visibility.Collapsed
            : Visibility.Visible;
        ParagraphTextBlock.TextAlignment = TextAlignment.Center;
        ParagraphTextBlock.HorizontalAlignment = HorizontalAlignment.Stretch;
        ParagraphTextBlock.VerticalAlignment = VerticalAlignment.Center;
    }

    private bool IsSongTitleOnlySlide(string text) => IsSongTitleSlide();

    private bool IsSongTitleSlide() =>
        !isTestProjection &&
        viewModel.IsLiveSongProjection &&
        viewModel.ActiveProjectionContent?.IsTitleSlide == true;

    private string GetProjectionTextForDisplay() =>
        isTestProjection ? ProjectionTestText : viewModel.SelectedParagraphText;

    private double CalculateLineHeight(double fontSize) =>
        fontSize * 1.14;

    private double GetSafeSingleScreenFontSize(double ceiling) =>
        ceiling * viewModel.ProjectionFontScaleMultiplier;

    private double FindMaximumFittingFontSize(string text, Size available, double minSize, double maxSize)
    {
        var contentType = viewModel.IsLiveSongProjection ? ProjectionContentType.Song :
                          viewModel.IsLiveBibleProjection ? ProjectionContentType.Bible :
                          ProjectionContentType.Sermon;
        return ProjectionAutoFitEngine.FindMaxFittingFontSize(
            text,
            available.Width,
            available.Height,
            minSize,
            maxSize,
            ParagraphTextBlock.FontWeight,
            ParagraphTextBlock.TextAlignment,
            contentType);
    }

    private bool DoesTextFit(string text, Size available, double fontSize)
    {
        var contentType = viewModel.IsLiveSongProjection ? ProjectionContentType.Song :
                          viewModel.IsLiveBibleProjection ? ProjectionContentType.Bible :
                          ProjectionContentType.Sermon;
        return ProjectionAutoFitEngine.DoesTextFit(
            text,
            available.Width,
            available.Height,
            fontSize,
            ParagraphTextBlock.FontWeight,
            ParagraphTextBlock.TextAlignment,
            contentType);
    }

    private IReadOnlyList<string> SplitIntoProjectionPages(string text, Size available, double fontSize)
    {
        var contentType = viewModel.IsLiveSongProjection ? ProjectionContentType.Song :
                          viewModel.IsLiveBibleProjection ? ProjectionContentType.Bible :
                          ProjectionContentType.Sermon;
        return ProjectionAutoFitEngine.SplitIntoCleanPages(
            text,
            available.Width,
            available.Height,
            fontSize,
            ParagraphTextBlock.FontWeight,
            ParagraphTextBlock.TextAlignment,
            contentType);
    }

    private static double GetBibleReferenceFontSize(Size availableSize) =>
        Math.Clamp(availableSize.Height * 0.085, 38, 78);
}

using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MessageFlow.App.FreePages;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.ViewModels;
using WpfDataFormats = System.Windows.DataFormats;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace MessageFlow.App;

/// <summary>1.0.12 free page: operator preview, drag and drop, Ctrl+V, B / L / Esc and video controls.</summary>
public partial class MainWindow
{
    private readonly DispatcherTimer freePageVideoTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer previewVideoWatchdog = new() { Interval = TimeSpan.FromSeconds(10) };

    private void InitializeFreePage()
    {
        FreePreviewStage.IsLive = false;
        FreePreviewStage.VideoFailed += (_, detail) => viewModel.ReportFreePageVideoFailed(detail);
        FreePreviewStage.VideoOpened += (_, _) =>
        {
            previewVideoWatchdog.Stop();
            viewModel.ReportFreePageVideoOpened();
        };
        previewVideoWatchdog.Tick += PreviewVideoWatchdog_Tick;
        viewModel.FreePageDraftChanged += UpdateFreePreview;
        viewModel.FreePageVideoRequested += HandleFreePageVideoRequest;
        viewModel.ThemeEditorRequested += OpenThemeEditor;
        viewModel.PropertyChanged += FreePage_ViewModelPropertyChanged;
        freePageVideoTimer.Tick += (_, _) =>
        {
            ReportFreePageVideoState();

            // 1.0.13: the operator sees a still picture of the video, renewed about once a second.
            if (++stillTicks % 4 == 0)
            {
                FreePreviewStage.RefreshStill();
                viewModel.RefreshVideoCopyText();
            }
        };
        viewModel.EnsureChurchLogoLoaded();
        ProjectionThemeService.Instance.Changed += () =>
        {
            previewThemeId = "\u0000";
            UpdateFreePreview();
        };
    }

    private string? previewThemeId;
    private int stillTicks;

    private void SetFreePageTabActive(bool active)
    {
        viewModel.SetFreePageMode(active);
        if (active)
        {
            UpdateFreePreview();
            freePageVideoTimer.Start();
        }
        else
        {
            freePageVideoTimer.Stop();

            // The silent preview never keeps decoding a video in the background.
            FreePreviewStage.CloseVideo();
            FreePreviewStage.Show(null);
        }
    }

    private void FreePage_ViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.LiveFreePage) && viewModel.IsFreePageMode)
        {
            UpdateFreePreview();
        }
    }

    /// <summary>The preview is the projector's own stage at the projector's size, shrunk to fit.</summary>
    private void UpdateFreePreview()
    {
        if (!viewModel.IsFreePageMode)
        {
            return;
        }

        var (width, height) = ProjectorStageSize();
        if (Math.Abs(FreePreviewStage.Width - width) > 0.5 || Math.Abs(FreePreviewStage.Height - height) > 0.5)
        {
            FreePreviewStage.Width = width;
            FreePreviewStage.Height = height;
        }

        var draft = viewModel.DraftFreePage;
        if (draft.ThemeId != previewThemeId)
        {
            previewThemeId = draft.ThemeId;
            FreePreviewStage.Look = ThemeLook.Resolve(ProjectionThemeService.Instance.Find(draft.ThemeId));
        }

        var showDraft = viewModel.CanPreviewFreePage || draft.Kind == FreePageKind.Text ? draft : null;

        // 1.0.13: the preview never decodes a copy of its own: it preloads the video for the
        // projector (one decoder) and shows still pictures of it.
        FreePreviewStage.Show(showDraft);
        WatchPreviewVideo(showDraft);
        FreePreviewPageText.Text = FreePreviewStage.PageCount > 1
            ? Loc.F("FreePage_PageOf", FreePreviewStage.PageIndex + 1, FreePreviewStage.PageCount)
            : string.Empty;
    }

    /// <summary>
    /// Some damaged files never raise a failure: a video the preview has not opened after 10 s is
    /// reported as one that cannot be played (it was never allowed on the projector).
    /// </summary>
    private void WatchPreviewVideo(FreePage? shown)
    {
        var waiting = shown is { Kind: FreePageKind.Video } && !viewModel.VideoControlsDriveProjector
            && FreePreviewStage.VideoState.IsOpen && !FreePreviewStage.IsVideoReady;
        if (!waiting)
        {
            previewVideoWatchdog.Stop();
            return;
        }

        if (!previewVideoWatchdog.IsEnabled)
        {
            previewVideoWatchdog.Start();
        }
    }

    private void PreviewVideoWatchdog_Tick(object? sender, EventArgs e)
    {
        previewVideoWatchdog.Stop();
        if (viewModel.IsFreePageVideo && !viewModel.VideoControlsDriveProjector
            && FreePreviewStage.VideoState.IsOpen && !FreePreviewStage.IsVideoReady)
        {
            viewModel.ReportFreePageVideoFailed("the video did not open within 10 s");
        }
    }

    private (double Width, double Height) ProjectorStageSize()
    {
        if (projectWindow is { IsLoaded: true } window && window.ActualWidth > 100 && window.ActualHeight > 100)
        {
            return (window.ActualWidth, window.ActualHeight);
        }

        try
        {
            var target = viewModel.ResolveLiveProjectionDisplayTarget();
            if (target.Width > 100 && target.Height > 100)
            {
                // The display bounds are in pixels; WPF lays out in 1/96-inch units.
                var scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
                return (target.Width / scale, target.Height / scale);
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projector size for the free page preview could not be read.", ex);
        }

        return (1920, 1080);
    }

    private FreePageStage VideoStageForControls(bool live) =>
        live && projectWindow is not null ? projectWindow.FreeStage : FreePreviewStage;

    private void HandleFreePageVideoRequest(bool live, string operation, double value)
    {
        var stage = VideoStageForControls(live);
        switch (operation)
        {
            case "play":
                stage.Play();
                break;
            case "pause":
                stage.Pause();
                break;
            case "seek":
                stage.Seek(TimeSpan.FromSeconds(value));
                break;
            case "volume":
                stage.SetVolume(value);
                break;
            case "loop":
                stage.SetLoop(value > 0.5);
                break;
            case "reload":
                FreePreviewStage.ReloadVideo();
                break;
            case "close":
                // 1.0.13: nothing to close: the projector takes the preview's preloaded decoder.
                break;
        }

        ReportFreePageVideoState();
    }

    private void ReportFreePageVideoState()
    {
        if (!viewModel.IsFreePageMode || !viewModel.IsFreePageVideo || FreePageVideoSlider.IsMouseCaptureWithin)
        {
            return;
        }

        viewModel.ReportFreePageVideoState(VideoStageForControls(viewModel.VideoControlsDriveProjector).VideoState);
    }

    /// <summary>Backgrounds and themes; "Use for the free page" sets the draft's theme.</summary>
    internal void OpenThemeEditor(string? selectedThemeId)
    {
        var window = new ThemeEditorWindow(selectedThemeId, themeId => viewModel.FreePageThemeId = themeId)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    // ---- Drag and drop ----

    private void FreePageWorkspace_DragOver(object sender, WpfDragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(WpfDataFormats.FileDrop) || e.Data.GetDataPresent(WpfDataFormats.Bitmap)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void FreePageWorkspace_Drop(object sender, WpfDragEventArgs e)
    {
        try
        {
            if (e.Data.GetData(WpfDataFormats.FileDrop) is string[] files)
            {
                viewModel.ImportFreePageFiles(files);
            }
            else
            {
                viewModel.ImportFreePageFiles([]);
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Dropped file could not be used.", ex);
            viewModel.ImportFreePageFiles([]);
        }

        e.Handled = true;
    }

    // ---- Keys ----

    /// <summary>
    /// B = black screen, L = church logo, Esc = back to the content, everywhere in the window
    /// except while typing; Ctrl+V on the free page pastes a picture.
    /// </summary>
    private bool TryHandleFreePageKey(WpfKeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Keyboard.Modifiers == ModifierKeys.Control && key == Key.V && viewModel.IsFreePageMode && !IsEditableInputFocused())
        {
            viewModel.PasteFreePageFromClipboard();
            return true;
        }

        if (Keyboard.Modifiers != ModifierKeys.None || IsEditableInputFocused())
        {
            return key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && TryReturnFromOverlayWhileTyping();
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
            default:
                return false;
        }
    }

    /// <summary>Esc in an empty text box still brings the projector back from black or logo.</summary>
    private bool TryReturnFromOverlayWhileTyping() =>
        Keyboard.FocusedElement is TextBox { Text.Length: 0 } && viewModel.ReturnFromProjectorOverlay();
}

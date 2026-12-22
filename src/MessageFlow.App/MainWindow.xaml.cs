using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MessageFlow.App.Localization;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using Microsoft.Win32;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace MessageFlow.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel;
    private ProjectWindow? projectWindow;
    private ProjectWindow? testProjectionWindow;
    private AdminToolsWindow? adminToolsWindow;
    private bool? liveProjectionIsFullscreen;
    private string? liveProjectionTargetKey;
    private Rect? savedLiveProjectionWindowedBounds;
    private int displayChangeVersion;
    private Task? backgroundDatabaseTask;
    private readonly TaskCompletionSource<Exception?> initialization = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public MainWindow(MainViewModel viewModel)
    {
        this.viewModel = viewModel;
        DataContext = viewModel;

        InitializeComponent();
        ApplySavedWindowPlacement();

        // Input stays off until the view-model has loaded its data
        IsEnabled = false;

        viewModel.ProjectRequested += ShowProjectionWindow;
        viewModel.ProjectionTestRequested += ShowProjectionTestWindow;
        viewModel.ProjectionPreviewRequested += ShowWindowedProjectionPreview;
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        viewModel.BibleScrollRequested += ViewModel_BibleScrollRequested;
        viewModel.BiblePhraseFocusRequested += inPhraseBox => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            TextBox box = inPhraseBox ? BiblePhraseBox : BibleSearchBox;
            box.Focus();
            box.CaretIndex = box.Text.Length;
        });
        SourceInitialized += (_, _) => KeepWholeOnScreen();
        StateChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, KeepWholeOnScreen);
        InitializeFreePage();
        viewModel.ChurchSongEditorRequested += OpenChurchSongEditor;
        SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;

        // 1.0.12 night check: when no control has the keyboard (Esc out of a text box clears it,
        // and a tab change hides the focused control), WPF gives the keys to nobody, so Ctrl+1..6,
        // B, L and the arrows did nothing until the operator clicked. Keep the keyboard in the
        // content instead.
        AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(MainWindow_LostKeyboardFocus), handledEventsToo: true);
        Activated += (_, _) => KeepKeyboardInWindow();
    }

    private void MainWindow_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is null)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, KeepKeyboardInWindow);
        }
    }

    /// <summary>Gives the keyboard back to the content when the active window has no focused control.</summary>
    internal void KeepKeyboardInWindow()
    {
        if (IsLoaded && IsEnabled && IsActive && Keyboard.FocusedElement is null)
        {
            ReturnFocusToContent();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
        viewModel.StopVideoCopies();
        base.OnClosed(e);
    }

    /// <summary>
    /// Raised (on a system thread) when a projector or TV is plugged in or unplugged, or a display
    /// changes resolution. Windows settles the new layout over a moment, so the projection window is
    /// re-placed once the changes stop.
    /// </summary>
    private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(async () =>
        {
            var version = ++displayChangeVersion;
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            if (version == displayChangeVersion)
            {
                HandleDisplayLayoutChanged();
                KeepWholeOnScreen();
            }
        });
    }

    /// <summary>
    /// Keeps the live projection on the projector and the operator controls on the computer screen
    /// after the display layout changed: fullscreen on the projector when one is connected, a normal
    /// window on the operator screen when the projector was unplugged (never a borderless topmost
    /// window covering the controls).
    /// </summary>
    private void HandleDisplayLayoutChanged()
    {
        try
        {
            viewModel.RefreshProjectionDisplayOptions();
            if (projectWindow is null || liveProjectionIsFullscreen is null)
            {
                return;
            }

            var displayTarget = viewModel.ResolveLiveProjectionDisplayTarget();
            var useFullscreen = ProjectionDisplayService.ShouldUseFullscreenProjection(displayTarget);
            var targetSignature = CreateDisplayTargetSignature(displayTarget);
            if (useFullscreen == liveProjectionIsFullscreen &&
                string.Equals(targetSignature, liveProjectionTargetKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            projectWindow.HideWhileMoving();
            if (useFullscreen)
            {
                ProjectionDisplayService.PrepareFullscreenWindow(projectWindow, displayTarget);
                ProjectionDisplayService.MaximizeOnTarget(projectWindow, displayTarget);
            }
            else
            {
                ProjectionDisplayService.ConfigureAdaptiveWindowedProjection(
                    projectWindow,
                    displayTarget,
                    preserveExistingWindowBounds: false,
                    savedWindowedBounds: savedLiveProjectionWindowedBounds);
            }

            projectWindow.ShowInPlace();
            liveProjectionIsFullscreen = useFullscreen;
            liveProjectionTargetKey = targetSignature;
            Activate();
            viewModel.ReportProjectionOpened(displayTarget, isTest: false, isAdaptiveWindowed: !useFullscreen);
            App.LogStartupMessage(
                $"Display layout changed; live projection moved: {(useFullscreen ? "fullscreen" : "windowed")}; " +
                $"selected={displayTarget.DeviceName}; bounds={displayTarget.BoundsDisplay}; screens={displayTarget.ScreenCount:N0}.");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection window could not follow the display change.", ex);
        }
    }

    public void AttachBackgroundDatabaseTask(Task task)
    {
        backgroundDatabaseTask = task;
    }

    /// <summary>Room (in WPF units) the workspace needs to show every button.</summary>
    internal const double WorkspaceWidth = 1000;
    internal const double WorkspaceHeight = 600;

    /// <summary>
    /// 1.0.14: a 1366x768 screen at 150 % has 911x512 units, less than the window's old minimum of
    /// 1000x600: even maximized, its bottom (with Settings) was below the screen. The whole
    /// workspace is now shrunk just enough to fit, instead of being cut.
    /// </summary>
    internal static double WorkspaceScale(double width, double height) =>
        Math.Clamp(Math.Min(width / WorkspaceWidth, height / WorkspaceHeight), 0.4, 1);

    private void WorkspaceHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var scale = WorkspaceScale(e.NewSize.Width, e.NewSize.Height);
        if ((WorkspaceRoot.LayoutTransform as System.Windows.Media.ScaleTransform)?.ScaleX != scale)
        {
            WorkspaceRoot.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        }
    }

    private void ApplySavedWindowPlacement()
    {
        var placement = MainWindowPlacementPreference.Load();
        if (placement is not null)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = placement.Left;
            Top = placement.Top;
            Width = placement.Width;
            Height = placement.Height;
            if (placement.IsMaximized)
            {
                WindowState = WindowState.Maximized;
            }
        }

        // 1.0.13: on a screen scaled to 150 % the window is taller than the room above the
        // taskbar: open full screen instead.
        if (Height > SystemParameters.WorkArea.Height || Width > SystemParameters.WorkArea.Width)
        {
            // 1.0.14: and the size the window goes back to when it is no longer maximized fits too.
            Width = Math.Min(Width, SystemParameters.WorkArea.Width);
            Height = Math.Min(Height, SystemParameters.WorkArea.Height);
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>
    /// 1.0.14: a window that is not maximized stays whole inside its screen when it opens, when it is
    /// restored and when the screens change, so no button (Settings included) is ever outside. In
    /// physical pixels, so it is right on screens with different scaling. A window the operator drags
    /// is left where it is put.
    /// </summary>
    private void KeepWholeOnScreen()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (WindowState != WindowState.Normal || handle == IntPtr.Zero || !GetWindowRect(handle, out var rect))
        {
            return;
        }

        var current = System.Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        var target = FitInside(current, System.Windows.Forms.Screen.FromHandle(handle).WorkingArea);
        if (target != current)
        {
            const uint noZOrderNoActivate = 0x0004 | 0x0010;
            SetWindowPos(handle, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, noZOrderNoActivate);
        }
    }

    internal static System.Drawing.Rectangle FitInside(System.Drawing.Rectangle window, System.Drawing.Rectangle area)
    {
        var width = Math.Min(window.Width, area.Width);
        var height = Math.Min(window.Height, area.Height);
        return new System.Drawing.Rectangle(
            Math.Clamp(window.X, area.X, area.Right - width),
            Math.Clamp(window.Y, area.Y, area.Bottom - height),
            width,
            height);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    protected override void OnClosing(CancelEventArgs e)
    {
        MainWindowPlacementPreference.Save(this);
        base.OnClosing(e);
        if (!e.Cancel)
        {
            sessionTimer?.Stop();
            SessionState.Clear();
            viewModel.SaveUserState();
        }
    }

    // ---- 1.0.13 F6: back where the operator was after a crash ----

    private DispatcherTimer? sessionTimer;
    private string? sessionWritten;

    private void StartNotingSession()
    {
        sessionTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        sessionTimer.Tick += (_, _) => NoteSession();
        sessionTimer.Start();
    }

    private void NoteSession()
    {
        viewModel.StartNewServiceIfDue();
        if (LibraryTabs.SelectedItem is not TabItem { Name: { Length: > 0 } tab })
        {
            return;
        }

        var json = new SessionState(tab, ReferenceEquals(LibraryTabs.SelectedItem, FreePageTab) ? null : viewModel.CurrentItemForRecovery()).ToJson();
        if (json != sessionWritten)
        {
            SessionState.Write(json);
            sessionWritten = json;
        }
    }

    /// <summary>The file is still there: the last run did not end through Close. Nothing is projected.</summary>
    private async Task ReopenAfterCrashAsync()
    {
        if (SessionState.Load() is not { } last)
        {
            return;
        }

        try
        {
            App.LogStartupMessage($"The last run did not close normally; reopening tab {last.Tab}.");
            if (FindName(last.Tab) is TabItem tab && !ReferenceEquals(LibraryTabs.SelectedItem, tab))
            {
                LibraryTabs.SelectedItem = tab;
            }

            if (last.Open is { } item && await viewModel.OpenProjectedTodayAsync(item))
            {
                viewModel.ShowStartupMessage(Loc.F("Recovery_Reopened", item.Label));
            }
            else
            {
                viewModel.ShowStartupMessage(Loc.T("Recovery_ReopenedTab"));
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("The place of the last run could not be reopened.", ex);
        }
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.SelectedBibleNavigationItem) ||
            viewModel.SelectedBibleNavigationItem is null)
        {
            return;
        }

        // Toolbar Previous/Next Verse commands update the view-model directly.
        // Keep the selected verse visible just as keyboard navigation does.
        Dispatcher.BeginInvoke(() =>
            BibleNavigationList.ScrollIntoView(viewModel.SelectedBibleNavigationItem));
    }

    private void ViewModel_BibleScrollRequested(BibleNavigationItemViewModel target)
    {
        // Loaded priority runs after the list has been rebuilt and measured, so the item's
        // container exists; at Normal priority ScrollIntoView could run first and do nothing.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            BibleNavigationList.UpdateLayout();
            BibleNavigationList.ScrollIntoView(target);
        });
    }

    /// <summary>
    /// Completes once startup data has loaded and the window accepts input. The result is the
    /// failure, if loading failed; App reports it after the splash has closed, so the message
    /// never opens underneath the topmost splash.
    /// </summary>
    public Task<Exception?> Initialization => initialization.Task;

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Exception? failure = null;
        try
        {
            // The rail has no container until the window loads, so the tab selected at
            // startup never reaches it through SelectionChanged. Seed it once here.
            UpdateNavigationRail();
            if (backgroundDatabaseTask is not null)
            {
                await backgroundDatabaseTask;
            }
            await viewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("MainWindow initialization failed.", ex);
            viewModel.StatusText = Loc.T("Status_StartupFailed");
            failure = ex;
        }
        finally
        {
            IsEnabled = true;
            SearchBox.Focus();
            initialization.TrySetResult(failure);
            _ = Task.Run(viewModel.BackUpChurchThings);
            await ReopenAfterCrashAsync();
            StartNotingSession();
            App.LogStartupMessage("Search ready and UI interactive.");
        }
    }

    private void ShowProjectionWindow()
    {
        try
        {
            var displayTarget = viewModel.ResolveLiveProjectionDisplayTarget();
            var useFullscreen = ProjectionDisplayService.ShouldUseFullscreenProjection(displayTarget);
            var targetSignature = CreateDisplayTargetSignature(displayTarget);
            var isNewWindow = projectWindow is null;
            if (projectWindow is null)
            {
                projectWindow = new ProjectWindow(viewModel);
                projectWindow.Closed += (closedSender, _) =>
                {
                    if (closedSender is Window closedWindow)
                    {
                        CaptureLiveProjectionWindowedBounds(closedWindow);
                    }

                    projectWindow = null;
                    liveProjectionIsFullscreen = null;
                    liveProjectionTargetKey = null;
                    UpdateProjectionClosedStatus();
                };
            }

            // Only now that the live window exists: closing the last projection window clears the
            // projected text, so the first projection after "Test the projector" was a black screen.
            CloseTestProjectionWindow();

            var targetChanged = !string.Equals(
                liveProjectionTargetKey,
                targetSignature,
                StringComparison.OrdinalIgnoreCase);
            var modeChanged = liveProjectionIsFullscreen != useFullscreen;
            var moves = isNewWindow || targetChanged || modeChanged;
            if (moves)
            {
                projectWindow.HideWhileMoving();
                if (useFullscreen)
                {
                    ProjectionDisplayService.PrepareFullscreenWindow(projectWindow, displayTarget);
                }
                else
                {
                    ProjectionDisplayService.ConfigureAdaptiveWindowedProjection(
                        projectWindow,
                        displayTarget,
                        preserveExistingWindowBounds: !isNewWindow && liveProjectionIsFullscreen == false,
                        savedWindowedBounds: isNewWindow ? savedLiveProjectionWindowedBounds : null);
                }

                liveProjectionIsFullscreen = useFullscreen;
                liveProjectionTargetKey = targetSignature;
            }

            if (isNewWindow)
            {
                projectWindow.Show();
                if (useFullscreen)
                {
                    ProjectionDisplayService.MaximizeOnTarget(projectWindow, displayTarget);
                    Activate();
                    Focus();
                }
                else
                {
                    ProjectionDisplayService.BringWindowedProjectionToFront(projectWindow);
                }
            }
            else if (useFullscreen && (targetChanged || modeChanged))
            {
                ProjectionDisplayService.MaximizeOnTarget(projectWindow, displayTarget);
            }
            else if (!useFullscreen)
            {
                ProjectionDisplayService.BringWindowedProjectionToFront(projectWindow);
            }

            if (moves)
            {
                projectWindow.ShowInPlace();
            }

            viewModel.ReportProjectionOpened(
                displayTarget,
                isTest: false,
                isAdaptiveWindowed: !useFullscreen);
            App.LogStartupMessage(
                $"Live projection mode: {(useFullscreen ? "fullscreen" : "windowed")}; " +
                $"selected={displayTarget.DeviceName}; bounds={displayTarget.BoundsDisplay}; screens={displayTarget.ScreenCount:N0}.");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection window could not be opened.", ex);
            viewModel.StatusText = Loc.F("Msg_ProjectionOpenFailed", ex.Message);
            UpdateProjectionClosedStatus();
        }
    }

    private void ShowProjectionTestWindow()
    {
        try
        {
            var displayTarget = viewModel.ResolveProjectionDisplayTarget();
            CloseLiveProjectionWindow();

            if (testProjectionWindow is null)
            {
                testProjectionWindow = ProjectWindow.CreateTestWindow(viewModel);
                testProjectionWindow.Closed += (_, _) =>
                {
                    testProjectionWindow = null;
                    UpdateProjectionClosedStatus();
                };

                if (ProjectionDisplayService.ShouldUseWindowedPreview(displayTarget))
                {
                    ProjectionDisplayService.PrepareWindowedPreviewWindow(testProjectionWindow, displayTarget);
                }
                else
                {
                    ProjectionDisplayService.PrepareFullscreenWindow(testProjectionWindow, displayTarget);
                }

                testProjectionWindow.Show();
                Activate();
                Focus();
            }

            var useWindowedPreview = ProjectionDisplayService.ShouldUseWindowedPreview(displayTarget);
            if (useWindowedPreview)
            {
                ProjectionDisplayService.ShowWindowedPreviewOnTarget(testProjectionWindow, displayTarget);
            }
            else
            {
                ProjectionDisplayService.MaximizeOnTarget(testProjectionWindow, displayTarget);
            }

            viewModel.ReportProjectionOpened(displayTarget, isTest: true, isWindowedPreview: useWindowedPreview);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection test window could not be opened.", ex);
            viewModel.StatusText = Loc.F("Msg_ProjectionTestOpenFailed", ex.Message);
            UpdateProjectionClosedStatus();
        }
    }

    private void ShowWindowedProjectionPreview()
    {
        try
        {
            var displayTarget = viewModel.ResolveProjectionDisplayTarget();
            if (projectWindow is null)
            {
                projectWindow = new ProjectWindow(viewModel);
                projectWindow.Closed += (_, _) =>
                {
                    projectWindow = null;
                    UpdateProjectionClosedStatus();
                };

                ProjectionDisplayService.PrepareWindowedPreviewWindow(projectWindow, displayTarget);
                projectWindow.Show();
            }

            CloseTestProjectionWindow();

            ProjectionDisplayService.ShowWindowedPreviewOnTarget(projectWindow, displayTarget);
            liveProjectionIsFullscreen = false;
            liveProjectionTargetKey = CreateDisplayTargetSignature(displayTarget);
            viewModel.ReportProjectionOpened(displayTarget, isTest: false, isWindowedPreview: true);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection preview window could not be opened.", ex);
            viewModel.StatusText = Loc.F("Msg_ProjectionPreviewOpenFailed", ex.Message);
            UpdateProjectionClosedStatus();
        }
    }

    private void CloseLiveProjectionWindow()
    {
        projectWindow?.Close();
    }

    private void CloseTestProjectionWindow()
    {
        testProjectionWindow?.Close();
    }

    private static string CreateDisplayTargetSignature(ProjectionDisplayTarget target)
    {
        return $"{target.PreferenceKey}|{target.Left:0}|{target.Top:0}|{target.Width:0}|{target.Height:0}|" +
               $"{target.DpiX:0}|{target.DpiY:0}";
    }

    private void UpdateProjectionClosedStatus()
    {
        if (projectWindow is null && testProjectionWindow is null)
        {
            viewModel.SetProjectionOpen(false);
        }
    }

    private void CaptureLiveProjectionWindowedBounds(Window window)
    {
        if (liveProjectionIsFullscreen != false ||
            window.WindowStyle != WindowStyle.SingleBorderWindow)
        {
            return;
        }

        var bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.Width, window.Height)
            : window.RestoreBounds;

        if (bounds.Width >= 360 && bounds.Height >= 300)
        {
            savedLiveProjectionWindowedBounds = bounds;
        }
    }

    private async void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control &&
            TryHandleProjectionTextSizeShortcut(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            KeyboardHelpWindow.ShowFor(this);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            // 1.0.12: inside an open Bible chapter, Ctrl+F finds words in that chapter.
            if (ReferenceEquals(LibraryTabs.SelectedItem, BibleTab) && viewModel.OpenBibleFindBar())
            {
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    BibleFindBox.Focus();
                    BibleFindBox.SelectAll();
                });
            }
            else if (ReferenceEquals(LibraryTabs.SelectedItem, SermonsTab) &&
                     (viewModel.IsSermonReadingMode || viewModel.SelectedSermon is not null) &&
                     !SearchBox.IsKeyboardFocusWithin)
            {
                // 1.0.12: same as the Bible: Ctrl+F inside a sermon finds words in that sermon.
                FocusThisSermonFind();
            }
            else
            {
                FocusActiveSearchBox();
            }

            e.Handled = true;
            return;
        }

        if (BibleFindBox.IsKeyboardFocusWithin)
        {
            if (e.Key is Key.Enter or Key.Return)
            {
                viewModel.MoveBibleFind((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Escape)
            {
                viewModel.CloseBibleFindBar();
                BibleNavigationList.Focus();
                e.Handled = true;
                return;
            }
        }

        if (TryHandleFreePageKey(e))
        {
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && TrySelectLibraryTab(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.A)
        {
            ShowAdminTools();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            HandleEscape(e);
            return;
        }

        if (ReferenceEquals(LibraryTabs.SelectedItem, BibleTab) &&
            (BibleSearchBox.IsKeyboardFocusWithin || BiblePhraseBox.IsKeyboardFocusWithin || BibleNavigationList.IsKeyboardFocusWithin))
        {
            if (e.Key == Key.Enter || e.Key == Key.Return)
            {
                e.Handled = true;
                // 1.0.12: Enter on a verse found by a word search projects it.
                if (viewModel.SelectedBibleNavigationItem is { IsSearchHit: true } hit)
                {
                    await viewModel.ProjectBibleSearchHitAsync(hit);
                    return;
                }

                if (!viewModel.IsBiblePhraseOpen)
                {
                    viewModel.RememberBibleSearch(viewModel.BibleSearchText);
                }

                await viewModel.ActivateSelectedBibleNavigationItemAsync();
                return;
            }

            if (e.Key is Key.Down or Key.Up && !BibleNavigationList.IsKeyboardFocusWithin)
            {
                MoveBibleNavigationSelection(e.Key == Key.Down ? 1 : -1);
                BibleNavigationList.Focus();
                e.Handled = true;
                return;
            }
        }

        if (Keyboard.Modifiers == ModifierKeys.None &&
            (e.Key == Key.Enter || e.Key == Key.Return) &&
            SearchBox.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            await viewModel.SearchNowAsync();
            return;
        }

        if (ReferenceEquals(LibraryTabs.SelectedItem, SermonsTab) &&
            SermonWithinSearchBox.IsKeyboardFocusWithin)
        {
            // 1.0.13 phase 3: Enter projects the paragraph found (or the number typed);
            // Down / Up (and Shift+Enter) move between the paragraphs found.
            if ((e.Key == Key.Enter || e.Key == Key.Return) && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                await viewModel.ProjectSermonFindSelectionAsync();
                return;
            }

            if ((e.Key == Key.Enter || e.Key == Key.Return) && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                viewModel.PreviousSermonWithinMatchCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (e.Key is (Key.Down or Key.Up) && Keyboard.Modifiers == ModifierKeys.None)
            {
                (e.Key == Key.Down ? viewModel.NextSermonWithinMatchCommand : viewModel.PreviousSermonWithinMatchCommand).Execute(null);
                e.Handled = true;
                return;
            }
        }

        // 1.0.13 phase 6: Enter on a line of "Already projected" projects it again.
        if ((e.Key == Key.Enter || e.Key == Key.Return) &&
            Keyboard.Modifiers == ModifierKeys.None &&
            ProjectedTodayList.IsKeyboardFocusWithin &&
            ProjectedTodayList.SelectedItem is ProjectedTodayEntry again)
        {
            e.Handled = true;
            SelectTabFor(again);
            await viewModel.ProjectAgainAsync(again);
            ProjectedTodayList.Focus();
            return;
        }

        if ((e.Key == Key.Enter || e.Key == Key.Return) &&
            Keyboard.Modifiers == ModifierKeys.None &&
            ParagraphResultsList.IsKeyboardFocusWithin &&
            viewModel.ProjectCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.ProjectCommand.Execute(null);
            return;
        }

        HandleNavigationKey(e);
    }

    /// <summary>
    /// Arrows, Page Up/Down and Space move to the next or previous paragraph (or page of a long
    /// one) from anywhere in the window, see <see cref="OperatorKeyboard"/>. A control that would
    /// otherwise use the key itself (a drop-down, a pill, a tab, a check box) never gets it, even
    /// when there is nothing to move to.
    /// </summary>
    private void ThisSermonChip_Click(object sender, RoutedEventArgs e) => FocusThisSermonFind();

    /// <summary>
    /// 1.0.14: after picking one of the places a printed number has, the keyboard goes back to the
    /// find box, as when the number has one place: Enter projects the chosen paragraph and Escape
    /// only closes the find (on the button, Enter would pick again and Escape left the sermon).
    /// </summary>
    private void PrintedNumberChoice_Click(object sender, RoutedEventArgs e) =>
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => SermonWithinSearchBox.Focus());

    /// <summary>"This sermon": open the selected sermon if needed and put the cursor in its find box.</summary>
    private void FocusThisSermonFind()
    {
        if (!viewModel.PrepareThisSermonFind())
        {
            ThisSermonChip.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, viewModel.IsThisSermonScope);
            return;
        }

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            SermonWithinSearchBox.Focus();
            SermonWithinSearchBox.SelectAll();
        });
    }

    /// <summary>Theme… in the Live panel: pick any theme for sermons, Bible and songs.</summary>
    private void LiveBackgroundTheme_Click(object sender, RoutedEventArgs e)
    {
        // The editor's "Also use this theme for sermons, Bible and songs" box saves the choice;
        // the chips follow through ProjectionThemeService.Changed.
        var current = ProjectionThemes.ProjectionThemeService.Instance.LibraryTheme?.Id;
        var window = new ThemeEditorWindow(current, null)
        {
            Owner = this
        };
        window.ShowDialog();
        viewModel.RefreshLiveBackgroundChips();
        ReturnFocusToContent();
    }

    /// <summary>Shares the height of the right panel between its parts (see <see cref="RightPanelLayout"/>).</summary>
    private void RightPanel_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.HeightChanged)
        {
            ApplyRightPanelLayout();
        }
    }

    private Services.RightPanelPreference rightPanel = Services.RightPanelPreference.Load();

    private void ApplyRightPanelLayout()
    {
        var sizes = RightPanelLayout.Compute(
            RightPanelGrid.ActualHeight, RightPanelTop.ActualHeight, RightPanelActions.ActualHeight, rightPanel.Open, rightPanel.Height);
        // Lines that only repeat what is already on screen go first.
        var detail = sizes.Compact ? Visibility.Collapsed : Visibility.Visible;
        RightPanelReadingMeta.Visibility = detail;
        RightPanelHeading.Visibility = detail;
        LiveBackgroundNote.Visibility = detail;
        // In Kiswahili this word pushed the chips onto a second line and the "already projected" list off the panel.
        LiveBackgroundLabel.Visibility = detail;
        TightenRightPanel(RightPanelGrid.ActualHeight < RightPanelLayout.TightBelow);
        // On the smallest screens, in an open sermon, this line only repeats the selected card beside it.
        RightPanelMeta.Visibility = RightPanelGrid.ActualHeight < RightPanelLayout.SmallestBelow && viewModel.IsSermonReadingMode
            ? Visibility.Collapsed
            : Visibility.Visible;
        var open = sizes.List > 0;
        viewModel.IsProjectedTodayOpen = open;
        ProjectedTodayBody.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        ProjectedTodaySplitter.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        ProjectedTodayList.MaxHeight = open ? sizes.List : 0;
        // A height the operator dragged is kept even when the list is shorter.
        ProjectedTodayList.Height = open && rightPanel.Height is not null ? sizes.List : double.NaN;
        RightPanelActionsScroll.MaxHeight = sizes.Actions;
    }

    private bool rightPanelIsTight;

    /// <summary>On a small screen, gives the room around the selected text back to the text (see <see cref="RightPanelLayout.TightBelow"/>).</summary>
    private void TightenRightPanel(bool tight)
    {
        if (tight == rightPanelIsTight)
        {
            return;
        }

        rightPanelIsTight = tight;
        // One line each; the tooltip has the whole text.
        foreach (var line in new[] { RightPanelTitleText, RightPanelMeta, RightPanelSearchStatus })
        {
            line.TextWrapping = tight ? TextWrapping.NoWrap : TextWrapping.Wrap;
            line.TextTrimming = tight ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        }

        if (tight)
        {
            SermonWithinSearchBox.MinHeight = 34;
            SermonWithinSearchBox.Padding = new Thickness(10, 4, 10, 4);
        }
        else
        {
            SermonWithinSearchBox.ClearValue(MinHeightProperty);
            SermonWithinSearchBox.ClearValue(PaddingProperty);
        }

        // The long names get the room that "Clear" does not need.
        RightPanelClearColumn.Width = tight ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        RightPanelPreview.Margin = tight ? new Thickness(0, 6, 0, 2) : new Thickness(0, 8, 0, 8);
        RightPanelText.FontSize = tight ? 17 : 19;
        RightPanelText.LineHeight = tight ? 23 : 26;

        Grid.SetRow(RightPanelPageIndicator, tight ? 1 : 0);
        Grid.SetColumn(RightPanelPageIndicator, tight ? 1 : 0);
        Grid.SetColumnSpan(RightPanelPageIndicator, tight ? 1 : 3);
        RightPanelPageIndicator.Margin = tight ? new Thickness(6, 0, 6, 0) : new Thickness(0, 0, 0, 4);

        // The favourite button: third of the first line, or a line of its own.
        ((Panel)RightPanelFavorite.Parent).Children.Remove(RightPanelFavorite);
        RightPanelFavorite.Margin = tight ? new Thickness(8, 0, 0, 0) : new Thickness(0, 4, 0, 0);
        RightPanelFavorite.MaxWidth = tight ? 110 : double.PositiveInfinity;
        Grid.SetColumn(RightPanelFavorite, tight ? 3 : 0);
        if (tight)
        {
            RightPanelProjectRow.Children.Add(RightPanelFavorite);
        }
        else
        {
            RightPanelActions.Children.Insert(RightPanelActions.Children.IndexOf(LiveBackgroundChips), RightPanelFavorite);
        }
    }

    private void ProjectedTodayHeader_Click(object sender, RoutedEventArgs e)
    {
        rightPanel = rightPanel with { Open = !viewModel.IsProjectedTodayOpen };
        rightPanel.Save();
        ApplyRightPanelLayout();
        ReturnFocusToContent();
    }

    private void ProjectedTodaySplitter_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        rightPanel = rightPanel with { Open = true, Height = Math.Max(RightPanelLayout.ListMinHeight, ProjectedTodayList.ActualHeight - e.VerticalChange) };
        ApplyRightPanelLayout();
    }

    private void ProjectedTodaySplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        // What is on screen, not how far the mouse went.
        rightPanel = rightPanel with { Height = ProjectedTodayList.ActualHeight };
        rightPanel.Save();
    }

    private void HandleNavigationKey(WpfKeyEventArgs e) =>
        OperatorKeyboard.Handle(e, Keyboard.Modifiers, Keyboard.FocusedElement as DependencyObject, TryMoveNext, TryMovePrevious);

    private bool TryMoveNext()
    {
        if (viewModel.NextProjectionPageCommand.CanExecute(null))
        {
            viewModel.NextProjectionPageCommand.Execute(null);
            return true;
        }

        if (viewModel.NextParagraphCommand.CanExecute(null))
        {
            viewModel.NextParagraphCommand.Execute(null);
            return true;
        }

        return false;
    }

    private bool TryMovePrevious()
    {
        if (viewModel.PreviousProjectionPageCommand.CanExecute(null))
        {
            viewModel.PreviousProjectionPageCommand.Execute(null);
            return true;
        }

        if (viewModel.PreviousParagraphCommand.CanExecute(null))
        {
            viewModel.PreviousScreen.Mark(DateTime.UtcNow);
            viewModel.PreviousParagraphCommand.Execute(null);
            return true;
        }

        return false;
    }

    /// <summary>
    /// After a drop-down closes, the keyboard goes back to the content so the next arrow moves the
    /// text, not the drop-down (see <see cref="ComboBoxFocus"/>).
    /// </summary>
    internal void ReturnFocusToContent()
    {
        if (!IsLoaded || !IsActive && !IsKeyboardFocusWithin)
        {
            return;
        }

        IInputElement target = ReferenceEquals(LibraryTabs.SelectedItem, BibleTab) && BibleNavigationList.IsVisible
            ? BibleNavigationList
            : ParagraphResultsList.IsVisible && ParagraphResultsList.Items.Count > 0
                ? ParagraphResultsList
                : LibraryTabs.SelectedItem as TabItem ?? (IInputElement)LibraryTabs;

        if (target is ListBox { SelectedItem: { } selected } list &&
            list.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem container)
        {
            target = container;
        }

        Keyboard.Focus(target);
    }

    private void HandleEscape(WpfKeyEventArgs e)
    {
        if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true })
        {
            return;
        }

        if (SermonWithinSearchBox.IsKeyboardFocusWithin)
        {
            viewModel.ClearSermonWithinSearchCommand.Execute(null);
            Keyboard.ClearFocus();
            e.Handled = true;
            return;
        }

        if (SearchBox.IsKeyboardFocusWithin && !string.IsNullOrEmpty(viewModel.SearchText))
        {
            viewModel.SearchText = string.Empty;
            e.Handled = true;
            return;
        }

        if (BiblePhraseBox.IsKeyboardFocusWithin)
        {
            // Esc empties the second box, then closes it.
            if (viewModel.BiblePhraseText.Length > 0)
            {
                viewModel.BiblePhraseText = string.Empty;
            }
            else
            {
                viewModel.CloseBiblePhraseCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        if (BibleSearchBox.IsKeyboardFocusWithin && !string.IsNullOrEmpty(viewModel.BibleSearchText))
        {
            viewModel.BibleSearchText = string.Empty;
            e.Handled = true;
            return;
        }

        if (SongSearchBox.IsKeyboardFocusWithin && !string.IsNullOrEmpty(viewModel.SongSearchText))
        {
            viewModel.SongSearchText = string.Empty;
            e.Handled = true;
            return;
        }

        if (IsEditableInputFocused())
        {
            Keyboard.ClearFocus();
            e.Handled = true;
            return;
        }

        if (viewModel.IsSermonReadingMode &&
            viewModel.BackToSermonSearchResultsCommand.CanExecute(null))
        {
            viewModel.BackToSermonSearchResultsCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (projectWindow is not null || testProjectionWindow is not null)
        {
            CloseLiveProjectionWindow();
            CloseTestProjectionWindow();
            e.Handled = true;
        }
    }

    private void FocusActiveSearchBox()
    {
        if (ReferenceEquals(LibraryTabs.SelectedItem, BibleTab))
        {
            BibleSearchBox.Focus();
            BibleSearchBox.SelectAll();
            return;
        }

        if (ReferenceEquals(LibraryTabs.SelectedItem, SongsTab))
        {
            SongSearchBox.Focus();
            SongSearchBox.SelectAll();
            return;
        }

        if (viewModel.IsSermonReadingMode)
        {
            SermonWithinSearchBox.Focus();
            SermonWithinSearchBox.SelectAll();
            return;
        }

        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private bool TrySelectLibraryTab(Key key)
    {
        TabItem? tab = key switch
        {
            Key.D1 or Key.NumPad1 => SermonsTab,
            Key.D2 or Key.NumPad2 => BibleTab,
            Key.D3 or Key.NumPad3 => SongsTab,
            Key.D4 or Key.NumPad4 => FavoritesTab,
            Key.D5 or Key.NumPad5 => HistoryTab,
            Key.D6 or Key.NumPad6 => FreePageTab,
            _ => null
        };

        if (tab is null)
        {
            return false;
        }

        LibraryTabs.SelectedItem = tab;
        return true;
    }

    private void AnimateLibraryTabChange()
    {
        var fade = new DoubleAnimation(0.88, 1, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        LibraryTabs.BeginAnimation(OpacityProperty, fade);
    }

    private static bool IsEditableInputFocused()
    {
        return Keyboard.FocusedElement is TextBox or PasswordBox or RichTextBox
            or ComboBox { IsEditable: true };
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

    private void MoveBibleNavigationSelection(int offset)
    {
        var itemCount = viewModel.BibleNavigationItems.Count;
        if (itemCount == 0)
        {
            return;
        }

        var currentIndex = viewModel.SelectedBibleNavigationItem is null
            ? -1
            : viewModel.BibleNavigationItems.IndexOf(viewModel.SelectedBibleNavigationItem);
        var nextIndex = currentIndex < 0
            ? 0
            : Math.Clamp(currentIndex + offset, 0, itemCount - 1);

        viewModel.SelectedBibleNavigationItem = viewModel.BibleNavigationItems[nextIndex];
        BibleNavigationList.ScrollIntoView(viewModel.SelectedBibleNavigationItem);
    }

    private void ParagraphResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ParagraphResultsList.SelectedItem is not { } selected)
        {
            return;
        }

        // After the pending layout, not now: a ScrollIntoView here forced a full layout of the new
        // results before the preview and the other bindings changed, which then needed a second
        // one (about 0.7 s when a search selects its first result).
        Dispatcher.BeginInvoke(
            () =>
            {
                if (ReferenceEquals(ParagraphResultsList.SelectedItem, selected))
                {
                    ParagraphResultsList.ScrollIntoView(selected);
                    KeepListKeyboardOn(selected);
                }
            },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>
    /// The arrows of the projection move the chosen paragraph; the keyboard must follow it, or the
    /// next Up/Down in the list would start again from the paragraph clicked long before.
    /// </summary>
    private void KeepListKeyboardOn(object selected)
    {
        if (ParagraphResultsList.IsKeyboardFocusWithin &&
            ParagraphResultsList.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem { IsKeyboardFocusWithin: false } item)
        {
            item.Focus();
        }
    }

    private async void FavoritesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FavoritesList.SelectedItem is SavedParagraphViewModel savedParagraph)
        {
            await viewModel.ProjectSavedParagraphAsync(savedParagraph);
        }
    }

    private async void BibleFavoritesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (BibleFavoritesList.SelectedItem is BibleFavoriteVerseViewModel favoriteVerse)
        {
            await viewModel.ProjectBibleFavoriteAsync(favoriteVerse);
        }
    }

    /// <summary>1.0.13 phase 6: a click shows the line in the preview; the church screen does not change.</summary>
    private async void ProjectedTodayList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(ProjectedTodayList, source) is not ListBoxItem item ||
            item.DataContext is not ProjectedTodayEntry entry ||
            FindAncestor<Button>(source) is not null)
        {
            return;
        }

        SelectTabFor(entry);
        await viewModel.OpenProjectedTodayAsync(entry);
        ProjectedTodayList.SelectedItem = entry;
        ProjectedTodayList.Focus();
    }

    private void SelectTabFor(ProjectedTodayEntry entry)
    {
        var tab = entry.Kind switch
        {
            ProjectionContentType.Bible => BibleTab,
            ProjectionContentType.Song => SongsTab,
            _ => SermonsTab
        };
        if (!ReferenceEquals(LibraryTabs.SelectedItem, tab))
        {
            LibraryTabs.SelectedItem = tab;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        while (element is not null and not T)
        {
            element = element is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        }

        return element as T;
    }

    /// <summary>A click on the saved page already chosen (it is, right after Save) shows it again.</summary>
    private void SavedFreePagesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(SavedFreePagesList, source) is ListBoxItem { IsSelected: true })
        {
            viewModel.ReopenSelectedFreePage();
        }
    }

    private async void HistoryList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (HistoryList.SelectedItem is SavedParagraphViewModel savedParagraph)
        {
            await viewModel.ProjectSavedParagraphAsync(savedParagraph);
        }
    }

    private async void BibleNavigationList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(BibleNavigationList, source) is not ListBoxItem item ||
            item.DataContext is not BibleNavigationItemViewModel navigationItem)
        {
            return;
        }

        viewModel.SelectedBibleNavigationItem = navigationItem;
        await viewModel.ActivateSelectedBibleNavigationItemAsync();
    }

    private async void LibraryTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, LibraryTabs))
        {
            return;
        }

        var bibleSelected = ReferenceEquals(LibraryTabs.SelectedItem, BibleTab);
        var songsSelected = ReferenceEquals(LibraryTabs.SelectedItem, SongsTab);
        var sermonsSelected = ReferenceEquals(LibraryTabs.SelectedItem, SermonsTab);
        if (!sermonsSelected)
        {
            Keyboard.ClearFocus();
        }

        viewModel.SetSermonWorkspaceActive(sermonsSelected);
        viewModel.SetBibleMode(bibleSelected);
        viewModel.SetSongsMode(songsSelected);
        SetFreePageTabActive(ReferenceEquals(LibraryTabs.SelectedItem, FreePageTab));

        UpdateNavigationRail();
        AnimateLibraryTabChange();

        if (bibleSelected)
        {
            BibleSearchBox.Focus();
        }
        else if (songsSelected)
        {
            SongSearchBox.Focus();
        }

        if (ReferenceEquals(LibraryTabs.SelectedItem, FavoritesTab))
        {
            await viewModel.RefreshFavoritesAsync();
        }

        if (ReferenceEquals(LibraryTabs.SelectedItem, HistoryTab))
        {
            await viewModel.RefreshProjectionHistoryAsync();
        }
    }

    /// <summary>
    /// Rail button to the tab it selects. The rail is a second way to drive
    /// <see cref="LibraryTabs"/>, never a second copy of the switching logic: it only sets
    /// SelectedItem, and LibraryTabs_SelectionChanged still does all the work.
    /// </summary>
    private IEnumerable<(ToggleButton Button, TabItem Tab)> NavigationRailButtons =>
    [
        (NavSermonsButton, SermonsTab),
        (NavBibleButton, BibleTab),
        (NavSongsButton, SongsTab),
        (NavFavoritesButton, FavoritesTab),
        (NavHistoryButton, HistoryTab),
        (NavFreePageButton, FreePageTab),
    ];

    /// <summary>
    /// Guards the two-way sync: selecting a tab re-checks its rail button, which would
    /// otherwise re-select the tab and recurse.
    /// </summary>
    private bool suppressNavigationRailSync;

    private void NavigationRailButton_Checked(object sender, RoutedEventArgs e)
    {
        if (suppressNavigationRailSync || sender is not ToggleButton button)
        {
            return;
        }

        foreach (var (candidate, tab) in NavigationRailButtons)
        {
            if (ReferenceEquals(candidate, button))
            {
                LibraryTabs.SelectedItem = tab;
                return;
            }
        }
    }

    /// <summary>
    /// Mirrors the current tab onto the rail. A ToggleButton would otherwise let the
    /// operator un-check the active button and leave the rail showing nothing selected,
    /// so the active one is re-checked rather than toggled off.
    /// </summary>
    private void UpdateNavigationRail()
    {
        suppressNavigationRailSync = true;
        try
        {
            foreach (var (button, tab) in NavigationRailButtons)
            {
                button.IsChecked = ReferenceEquals(LibraryTabs.SelectedItem, tab);
            }
        }
        finally
        {
            suppressNavigationRailSync = false;
        }
    }

    /// <summary>1.0.13 phase 5: the operator's settings; the administration from there asks for the PIN.</summary>
    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow(viewModel)
        {
            Owner = this
        };
        window.ShowDialog();
        if (window.AdministrationRequested)
        {
            ShowAdminTools(unlocked: true);
        }
    }

    private void ShowAdminTools(bool unlocked = false)
    {
        if (adminToolsWindow is not null)
        {
            adminToolsWindow.Activate();
            adminToolsWindow.Focus();
            return;
        }

        // 1.0.13 phase 5: library import, sources, backups and repairs only with the PIN.
        if (!unlocked && !AdminPinWindow.Unlock(this))
        {
            return;
        }

        var window = new AdminToolsWindow(viewModel)
        {
            Owner = this
        };
        adminToolsWindow = window;
        try
        {
            window.ShowDialog();
        }
        finally
        {
            adminToolsWindow = null;
        }
    }
}

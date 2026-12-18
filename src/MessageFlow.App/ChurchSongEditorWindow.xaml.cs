using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.Localization;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace MessageFlow.App;

/// <summary>1.0.13 F5: "New song" / "Edit the song".</summary>
public partial class ChurchSongEditorWindow : Window
{
    private readonly MainViewModel main;
    private readonly ChurchSongEditorViewModel editor;
    private Point dragStart;
    private EditorSlide? dragged;
    private bool deleted;

    /// <param name="projector">Size of the projector in WPF units, for a preview that looks exactly like it.</param>
    public ChurchSongEditorWindow(MainViewModel main, ChurchSong song, Size projector)
    {
        this.main = main;
        editor = new ChurchSongEditorViewModel(song, main.SaveChurchSong);
        InitializeComponent();
        WindowPlacement.ConfigureDialog(this, 1280, 800, 980, 560, canResize: true);
        PreviewStage.Width = projector.Width;
        PreviewStage.Height = projector.Height;
        PreviewStage.OperatorScale = main.ProjectionFontScaleMultiplier * main.ProjectionSizePresetFactor;
        editor.PreviewChanged += UpdatePreview;
        DataContext = editor;
        Loaded += (_, _) =>
        {
            UpdatePreview();
            SongTitleBox.Focus();
        };
    }

    private void UpdatePreview()
    {
        PreviewStage.Show(editor.Title.Trim(), editor.Selected?.Text ?? string.Empty, editor.Selected?.Style ?? ChurchSlideStyle.Default);
        PagesNote.Text = PreviewStage.PageCount > 1 ? Loc.F("ChurchSong_SeveralPages", PreviewStage.PageCount) : string.Empty;
    }

    private void Project_Click(object sender, RoutedEventArgs e)
    {
        var index = editor.CurrentIndex;
        if (index < 0)
        {
            editor.Message = Loc.T("ChurchSong_NothingToProject");
            return;
        }

        editor.Message = main.ProjectChurchSlide(editor.Current, index)
            ? Loc.F("ChurchSong_Projected", editor.Selected!.Label)
            : main.StatusText;
        Activate();
    }

    private void Themes_Click(object sender, RoutedEventArgs e)
    {
        new ThemeEditorWindow(editor.Selected?.Style.ThemeId, id =>
        {
            editor.ReloadThemes();
            editor.Background = editor.Backgrounds.FirstOrDefault(choice => choice.Id == id);
            editor.ReloadThemes();
        }, "ChurchSong_UseBackground") { Owner = this }.ShowDialog();
        editor.ReloadThemes();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (editor.HasChanges && !editor.Save())
        {
            return;
        }

        if (main.ExportChurchSongs(this, [editor.Current]) is { } message)
        {
            editor.Message = message;
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        // Everyone writes and corrects songs; only the administrator takes one away.
        if (!AdminPinWindow.Unlock(this) ||
            MessageBox.Show(this, Loc.F("ChurchSong_DeleteConfirm", editor.Current.Title), Loc.T("ChurchSong_Delete"),
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        if (main.DeleteChurchSong(editor.Current))
        {
            deleted = true;
            Close();
        }
        else
        {
            editor.Message = main.StatusText;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (deleted || !editor.HasChanges)
        {
            return;
        }

        var answer = MessageBox.Show(this, Loc.T("ChurchSong_SaveBeforeClosing"), editor.WindowTitle, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        e.Cancel = answer is MessageBoxResult.Cancel or MessageBoxResult.None || (answer == MessageBoxResult.Yes && !editor.Save());
    }

    private void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            editor.Save();
            e.Handled = true;
        }
        else if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            KeyboardHelpWindow.ShowFor(this);
        }
        else if (e.Key == Key.Escape && LyricsPanel.Visibility == Visibility.Visible)
        {
            ShowLyricsPanel(false);
            e.Handled = true;
        }
    }

    // ---- Paste the whole lyrics ----

    private void PasteLyrics_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            LyricsBox.Text = Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Another program holds the clipboard: the operator pastes with Ctrl+V.
            LyricsBox.Text = string.Empty;
        }

        ShowLyricsPanel(true);
    }

    private void CancelLyrics_Click(object sender, RoutedEventArgs e) => ShowLyricsPanel(false);

    private void SplitLyrics_Click(object sender, RoutedEventArgs e)
    {
        if (editor.AddLyrics(LyricsBox.Text) > 0)
        {
            ShowLyricsPanel(false);
        }
        else
        {
            LyricsBox.Focus();
        }
    }

    private void ShowLyricsPanel(bool show)
    {
        LyricsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        (show ? LyricsBox : SlideTextBox).Focus();
    }

    // ---- Drag a slide to another place ----
    // Windows' own drag and drop runs a loop of its own that can hold the whole program; here the
    // slide simply takes the place of the one the mouse passes over.

    private void SlideList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragStart = e.GetPosition(SlideList);
        dragged = ItemAt(e.OriginalSource)?.DataContext as EditorSlide;
    }

    private void SlidePanel_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (dragged is null)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndDrag();
            return;
        }

        var position = e.GetPosition(SlideList);
        if (!SlidePanel.IsMouseCaptured)
        {
            if (Math.Abs(position.Y - dragStart.Y) < 8)
            {
                return;
            }

            // From here the list no longer follows the mouse with its selection.
            SlidePanel.CaptureMouse();
            SlidePanel.Cursor = Cursors.SizeNS;
        }

        var from = editor.Slides.IndexOf(dragged);
        var to = from;
        for (var index = 0; index < editor.Slides.Count; index++)
        {
            if (index == from || SlideList.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem { IsVisible: true } item)
            {
                continue;
            }

            var middle = item.TranslatePoint(new Point(0, item.ActualHeight / 2), SlideList).Y;
            if (index < from && position.Y < middle)
            {
                to = Math.Min(to, index);
            }
            else if (index > from && position.Y > middle)
            {
                to = Math.Max(to, index);
            }
        }

        if (to != from)
        {
            editor.Move(from, to);
            SlideList.ScrollIntoView(dragged);
            SlideList.UpdateLayout();
        }

        e.Handled = true;
    }

    private void SlidePanel_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => EndDrag();

    private void SlidePanel_LostMouseCapture(object sender, WpfMouseEventArgs e)
    {
        if (!SlidePanel.IsMouseCaptured && SlidePanel.Cursor is not null)
        {
            EndDrag();
        }
    }

    private void EndDrag()
    {
        dragged = null;
        SlidePanel.Cursor = null;
        SlidePanel.ReleaseMouseCapture();
    }

    private static ListBoxItem? ItemAt(object source)
    {
        var element = source as DependencyObject;
        while (element is not null and not ListBoxItem)
        {
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return element as ListBoxItem;
    }
}

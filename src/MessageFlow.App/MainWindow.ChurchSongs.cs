using System.Windows;
using MessageFlow.App.Localization;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App;

public partial class MainWindow
{
    private ChurchSongEditorWindow? churchSongEditor;

    /// <summary>
    /// The editor stays beside the main window, so the operator can still blank the projector or go
    /// back to a verse while a song is being written.
    /// </summary>
    private void OpenChurchSongEditor(ChurchSong song)
    {
        if (churchSongEditor is not null)
        {
            viewModel.StatusText = Loc.T("ChurchSong_EditorAlreadyOpen");
            churchSongEditor.Activate();
            return;
        }

        var (width, height) = ProjectorStageSize();
        churchSongEditor = new ChurchSongEditorWindow(viewModel, song, new Size(width, height)) { Owner = this };
        churchSongEditor.Closed += (_, _) =>
        {
            churchSongEditor = null;
            Activate();
            ReturnFocusToContent();
        };
        churchSongEditor.Show();
    }

    private void ImportChurchSongs_Click(object sender, RoutedEventArgs e)
    {
        viewModel.ImportChurchSongs(this);
        ReturnFocusToContent();
    }

    private void ExportChurchSongs_Click(object sender, RoutedEventArgs e)
    {
        viewModel.ExportAllChurchSongs(this);
        ReturnFocusToContent();
    }
}

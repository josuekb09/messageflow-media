using System.Diagnostics;
using System.IO;
using System.Windows;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.Services;
using MessageFlow.Data;
using Microsoft.Win32;

namespace MessageFlow.App.ViewModels;

/// <summary>1.0.13 F6: what keeps the church's work safe across crashes, updates and damaged files.</summary>
public sealed partial class MainViewModel
{
    private RelayCommand? restoreChurchBackupCommand;
    private RelayCommand? openChurchBackupFolderCommand;

    private DateTime keepStartupMessageUntil;

    /// <summary>
    /// A message of the start (projector, recovery, repair): the empty search that runs while the
    /// window settles does not replace it with the search hint for a few seconds.
    /// </summary>
    public void ShowStartupMessage(string text)
    {
        StatusText = text;
        keepStartupMessageUntil = DateTime.UtcNow.AddSeconds(8);
    }

    /// <summary>Something the start did for the operator (already in the menu language), shown once in the status line.</summary>
    public static string? StartupNotice { get; set; }

    internal ChurchBackup ChurchBackup => new(MessageFlowDatabase.DefaultDatabasePath, MessageFlowDatabase.UserSettingsDirectory, ChurchSongs);

    public RelayCommand RestoreChurchBackupCommand =>
        restoreChurchBackupCommand ??= new RelayCommand(RestoreChurchBackup, () => !IsDatabaseOperationRunning);

    public RelayCommand OpenChurchBackupFolderCommand =>
        openChurchBackupFolderCommand ??= new RelayCommand(OpenChurchBackupFolder);

    /// <summary>The line of the status bar at the end of the start: what the start did, otherwise the projector.</summary>
    private string StartupStatus()
    {
        if (StartupNotice is { } notice)
        {
            StartupNotice = null;
            return notice;
        }

        try
        {
            if (ProjectionDisplayService.GetDisplayTargets().Count < 2)
            {
                return Loc.T("Startup_NoProjector");
            }

            return Loc.F("Startup_ProjectorFound", ResolveLiveProjectionDisplayTarget().StatusDisplayName);
        }
        catch (Exception ex)
        {
            App.LogStartupError("The screens could not be listed at startup.", ex);
            return Loc.T("Sermon_SearchHint");
        }
    }

    /// <summary>What is in the preview now, in the form "Already projected" uses to open it again.</summary>
    public ProjectedTodayEntry? CurrentItemForRecovery()
    {
        try
        {
            if (IsBibleMode)
            {
                return SelectedBibleVerse is { } verse ? CreateProjectedTodayEntry(CreateBibleSnapshot(verse)) : null;
            }

            if (IsSongsMode)
            {
                return SelectedSong is { } song && SelectedSongSection is { } section && song.SongId != 0
                    ? CreateProjectedTodayEntry(CreateSongSnapshot(song, section))
                    : null;
            }

            return SelectedParagraph is { } paragraph ? CreateProjectedTodayEntry(CreateSermonSnapshot(paragraph)) : null;
        }
        catch (Exception ex)
        {
            App.LogStartupError("The item in the preview could not be noted for a recovery.", ex);
            return null;
        }
    }

    /// <summary>Background, after the start: the weekly copies.</summary>
    public void BackUpChurchThings()
    {
        BackUpChurchSongs();
        try
        {
            if (ChurchBackup.BackupIfDue(DateTime.Now) is { } copy)
            {
                App.LogStartupMessage($"Settings, favourites, history and church songs backed up: {Path.GetFileName(copy)}.");
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("The weekly copy could not be made.", ex);
        }
    }

    /// <summary>When MessageFlow closes: the favourites and history beside the church songs, for the next installation.</summary>
    public void SaveUserState()
    {
        try
        {
            ChurchBackup.SaveState();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Favourites and history could not be saved beside the church songs.", ex);
        }
    }

    private void RestoreChurchBackup()
    {
        var backup = ChurchBackup;
        var owner = WindowPlacement.ResolveOwner();
        if (backup.Backups().Count == 0)
        {
            MessageBox.Show(owner, Loc.T("Backup_None"), Loc.T("Backup_Section"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Backup_DialogTitle"),
            Filter = Loc.T("Backup_Filter"),
            InitialDirectory = ChurchSongs.BackupDirectory,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(owner) != true ||
            MessageBox.Show(owner, Loc.F("Backup_Confirm", Path.GetFileName(dialog.FileName)), Loc.T("Backup_Section"),
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            var (lines, songs) = backup.Restore(dialog.FileName);
            StatusText = Loc.F("Backup_Restored", lines, songs);
            _ = LoadFavoritesAsync();
            _ = LoadProjectionHistoryAsync();
            ReloadChurchSongs(null);
            MessageBox.Show(owner, StatusText, Loc.T("Backup_Section"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("A copy could not be put back.", ex);
            StatusText = Loc.F("Backup_Failed", ex.Message);
            MessageBox.Show(owner, StatusText, Loc.T("Backup_Section"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenChurchBackupFolder()
    {
        try
        {
            Directory.CreateDirectory(ChurchSongs.BackupDirectory);
            Process.Start(new ProcessStartInfo { FileName = ChurchSongs.BackupDirectory, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            App.LogStartupError("The folder of the copies could not be opened.", ex);
            StatusText = Loc.F("Msg_OpenBackupFolderFailed", ex.Message);
        }
    }
}

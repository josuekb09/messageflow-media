using System.IO;
using System.Windows;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Data.ChurchSongs;
using MessageFlow.Search;
using Microsoft.Win32;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// 1.0.13 F5: the church's own songs beside those of the library. They have negative numbers in the
/// song list, so they can never be taken for a library song, and are read from their own database.
/// </summary>
public sealed partial class MainViewModel
{
    private const int SlidesPerSong = 1000;

    private ChurchSongIndex? churchSongIndex;
    private bool isChurchSongsOnly;
    private int? songToSelect;
    private string? songListMessage;
    private RelayCommand? newChurchSongCommand;
    private RelayCommand? editChurchSongCommand;

    internal ChurchSongStore ChurchSongs { get; set; } = new(ChurchSongStore.DefaultDirectory);

    /// <summary>The main window opens the editor (Id 0 = a new song).</summary>
    public event Action<ChurchSong>? ChurchSongEditorRequested;

    /// <summary>"Church songs" instead of "All songs".</summary>
    public bool IsChurchSongsOnly
    {
        get => isChurchSongsOnly;
        set
        {
            if (SetProperty(ref isChurchSongsOnly, value))
            {
                OnPropertyChanged(nameof(IsAllSongs));
                OnPropertyChanged(nameof(SongEmptyStateTitle));
                OnPropertyChanged(nameof(SongEmptyStateDetail));
                QueueSongSearch();
            }
        }
    }

    public bool IsAllSongs
    {
        get => !IsChurchSongsOnly;
        set => IsChurchSongsOnly = !value;
    }

    public RelayCommand NewChurchSongCommand => newChurchSongCommand ??= new RelayCommand(
        () => ChurchSongEditorRequested?.Invoke(new ChurchSong { Language = ContentLanguageCode }));

    public RelayCommand EditChurchSongCommand => editChurchSongCommand ??= new RelayCommand(
        () =>
        {
            if (FindChurchSong(SelectedSong?.SongId) is { } song)
            {
                ChurchSongEditorRequested?.Invoke(song);
            }
        },
        () => SelectedSong is { IsChurchSong: true });

    private ChurchSongIndex ChurchIndex
    {
        get
        {
            if (churchSongIndex is null)
            {
                try
                {
                    churchSongIndex = new ChurchSongIndex(ChurchSongs.All());
                }
                catch (Exception ex)
                {
                    // The library songs stay usable; nothing is written over the file.
                    App.LogStartupError("The church songs could not be read.", ex);
                    return new ChurchSongIndex([]);
                }
            }

            return churchSongIndex;
        }
    }

    private ChurchSong? FindChurchSong(int? songId) => songId is { } id && id < 0 ? ChurchIndex.Find(-id) : null;

    public ChurchSong SaveChurchSong(ChurchSong song)
    {
        var saved = ChurchSongs.Save(song);
        ReloadChurchSongs(-saved.Id);
        return saved;
    }

    public bool DeleteChurchSong(ChurchSong song)
    {
        try
        {
            ChurchSongs.Delete(song.Id);
            App.LogStartupMessage($"Church song {song.Id} deleted by the administrator.");
            songListMessage = Loc.F("ChurchSong_Deleted", song.Title);
            ReloadChurchSongs(null);
            return true;
        }
        catch (Exception ex)
        {
            App.LogStartupError("A church song could not be deleted.", ex);
            StatusText = Loc.F("ChurchSong_SaveFailed", ex.Message);
            return false;
        }
    }

    private void ReloadChurchSongs(int? select)
    {
        churchSongIndex = null;
        songToSelect = select;
        OnPropertyChanged(nameof(SongEmptyStateTitle));
        OnPropertyChanged(nameof(SongEmptyStateDetail));
        QueueSongSearch();
    }

    /// <summary>Puts the church songs found in front of the library songs of the same rank.</summary>
    private List<SongResultViewModel> WithChurchSongs(IEnumerable<SongResultViewModel> library, string query)
    {
        var church = ChurchIndex.Search(query, IsChurchSongsOnly ? null : ContentLanguageCode)
            .Select(hit => (hit.Rank, Song: SongResultOf(hit.Song, hit.Order)));
        return IsChurchSongsOnly
            ? church.Select(hit => hit.Song).ToList()
            : church.Concat(library.Select(song => (Rank: ChurchSongIndex.RankOfTitle(song.Title, query), Song: song)))
                .OrderBy(entry => entry.Rank).Select(entry => entry.Song).ToList();
    }

    private static SongResultViewModel SongResultOf(ChurchSong song, int order)
    {
        var (slide, number) = song.InOrder()[order];
        return new SongResultViewModel(new SongSearchResult(
            -song.Id, SlideId(song, order), song.Title, Loc.T("ChurchSong_List"),
            song.Author.Length > 0 ? song.Author : Loc.T("ChurchSong_OnlyHere"),
            Loc.T("ChurchSong_OnlyHere"), string.Empty, CardLabels.SongSlide(slide.Kind, number), slide.Text, song.MusicalKey));
    }

    private static int SlideId(ChurchSong song, int order) => -((song.Id * SlidesPerSong) + order + 1);

    private static List<SongSectionViewModel> SectionsOf(ChurchSong song) =>
        song.InOrder().Select((item, order) => new SongSectionViewModel(
            SlideId(song, order), -song.Id, order + 1, item.Slide.Kind.ToString(), CardLabels.SongSlide(item.Slide.Kind, item.Number), item.Slide.Text)
        {
            Style = item.Slide.Style
        }).ToList();

    /// <summary>"Project" in the editor, saved or not. <paramref name="slideIndex"/> counts the slides of the song.</summary>
    public bool ProjectChurchSlide(ChurchSong song, int slideIndex)
    {
        var order = song.InOrder().ToList().FindIndex(item => ReferenceEquals(item.Slide, song.Slides[slideIndex]));
        var section = SectionsOf(song)[order];
        if (!TrySetLiveProjection(CreateSongSnapshot(SongResultOf(song, order), section)))
        {
            return false;
        }

        StatusText = Loc.F("Msg_ProjectingSong", song.Title, section.SectionLabel);
        ProjectRequested?.Invoke();
        return true;
    }

    /// <summary>Returns what to tell the operator, or null when they cancelled.</summary>
    public string? ExportChurchSongs(Window owner, IReadOnlyList<ChurchSong> songs)
    {
        var name = songs.Count == 1 ? songs[0].Title : Loc.T("ChurchSong_List");
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("ChurchSong_Export"),
            FileName = string.Concat(name.Split(Path.GetInvalidFileNameChars())) + ChurchSongFile.Extension,
            Filter = $"{Loc.T("ChurchSong_FileType")}|*{ChurchSongFile.Extension}",
            DefaultExt = ChurchSongFile.Extension,
            AddExtension = true
        };
        if (dialog.ShowDialog(owner) != true)
        {
            return null;
        }

        try
        {
            ChurchSongThemes.Pack(songs, ProjectionThemeService.Instance).Write(dialog.FileName);
            return Loc.F("ChurchSong_Exported", songs.Count, Path.GetFileName(dialog.FileName));
        }
        catch (Exception ex)
        {
            App.LogStartupError("Church songs could not be exported.", ex);
            return Loc.F("ChurchSong_SaveFailed", ex.Message);
        }
    }

    public void ExportAllChurchSongs(Window owner)
    {
        var songs = ChurchIndex.Songs;
        StatusText = songs.Count == 0 ? Loc.T("ChurchSong_NoneYet") : ExportChurchSongs(owner, songs) ?? StatusText;
    }

    public void ImportChurchSongs(Window owner)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("ChurchSong_Import"),
            Filter = $"{Loc.T("ChurchSong_FileType")}|*{ChurchSongFile.Extension}",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(owner) != true)
        {
            return;
        }

        try
        {
            if (ChurchSongFile.Read(dialog.FileName) is not { } file)
            {
                StatusText = Loc.T("ChurchSong_NotASongFile");
                return;
            }

            ChurchSongThemes.Unpack(file, ProjectionThemeService.Instance);
            var (added, already) = ChurchSongs.Import(file.Songs);
            songListMessage = Loc.F("ChurchSong_Imported", added, already);
            ReloadChurchSongs(null);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Church songs could not be imported.", ex);
            StatusText = Loc.F("ChurchSong_SaveFailed", ex.Message);
        }
    }

    /// <summary>One copy a week of the church songs, the last 8 kept.</summary>
    public void BackUpChurchSongs()
    {
        try
        {
            if (ChurchSongs.BackupIfDue(DateTime.Now) is { } copy)
            {
                App.LogStartupMessage($"Church songs backed up: {Path.GetFileName(copy)}.");
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("The church songs could not be backed up.", ex);
        }
    }
}

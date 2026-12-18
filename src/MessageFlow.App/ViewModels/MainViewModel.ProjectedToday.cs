using System.Collections.ObjectModel;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.Services;
using MessageFlow.Search;

namespace MessageFlow.App.ViewModels;

/// <summary>1.0.13 phase 6: the "Already projected" column (today's service).</summary>
public sealed partial class MainViewModel
{
    private ProjectedTodayLog? projectedTodayLog;
    private RelayCommand<ProjectedTodayEntry>? toggleProjectedTodayPinCommand;

    public ProjectedTodayLog ProjectedTodayLog
    {
        get
        {
            if (projectedTodayLog is null)
            {
                projectedTodayLog = new ProjectedTodayLog();
                projectedTodayLog.Load();
                projectedTodayLog.Entries.CollectionChanged += (_, _) =>
                {
                    ProjectedTodayVersion++;
                    OnPropertyChanged(nameof(ProjectedTodayVersion));
                    OnPropertyChanged(nameof(IsProjectedTodayEmpty));
                    OnPropertyChanged(nameof(ProjectedTodayHeaderText));
                };
            }

            return projectedTodayLog;
        }
    }

    public ObservableCollection<ProjectedTodayEntry> ProjectedToday => ProjectedTodayLog.Entries;

    /// <summary>Changes with every projection, so the "✓ 21:32" of the list rows is read again.</summary>
    public int ProjectedTodayVersion { get; private set; }

    /// <summary>The panel under the preview is open (see <see cref="RightPanelLayout"/>).</summary>
    public bool IsProjectedTodayOpen
    {
        get => isProjectedTodayOpen;
        set
        {
            if (SetProperty(ref isProjectedTodayOpen, value))
            {
                OnPropertyChanged(nameof(ProjectedTodayHeaderText));
            }
        }
    }

    private bool isProjectedTodayOpen;

    /// <summary>"Already projected · 5 ▾".</summary>
    public string ProjectedTodayHeaderText => Loc.F("ProjectedToday_Header", ProjectedToday.Count) + (IsProjectedTodayOpen ? " ▴" : " ▾");

    public bool IsProjectedTodayEmpty => ProjectedToday.Count == 0;

    public RelayCommand<ProjectedTodayEntry> ToggleProjectedTodayPinCommand =>
        toggleProjectedTodayPinCommand ??= new RelayCommand<ProjectedTodayEntry>(
            entry => { if (entry is not null) { ProjectedTodayLog.TogglePin(entry); } },
            entry => entry is not null);

    /// <summary>Called for everything that reached the church screen.</summary>
    private void RecordProjectedToday(ProjectedContentSnapshot snapshot)
    {
        // A church song projected before it is saved cannot be opened again from the list.
        if (snapshot.ContentType == ProjectionContentType.Song && snapshot.SourceId == 0)
        {
            return;
        }

        try
        {
            ProjectedTodayLog.Record(CreateProjectedTodayEntry(snapshot));
        }
        catch (Exception ex)
        {
            App.LogStartupError("Already-projected column could not record a projection.", ex);
        }
    }

    private ProjectedTodayEntry CreateProjectedTodayEntry(ProjectedContentSnapshot snapshot)
    {
        switch (snapshot.ContentType)
        {
            case ProjectionContentType.Bible:
            {
                var verse = SelectedBibleVerse?.VerseId == snapshot.ItemId
                    ? SelectedBibleVerse
                    : BibleResults.FirstOrDefault(candidate => candidate.VerseId == snapshot.ItemId);
                return new ProjectedTodayEntry
                {
                    Kind = snapshot.ContentType,
                    SourceId = snapshot.SourceId,
                    ItemId = snapshot.ItemId,
                    Label = snapshot.Title,
                    Detail = snapshot.SourceKey,
                    Verse = verse is null ? null : new BibleSearchResult(
                        verse.VerseId, verse.TranslationId, verse.TranslationName, verse.TranslationAbbreviation,
                        verse.BookId, verse.BookName, verse.BookOrder, verse.Chapter, verse.Verse, verse.Text)
                };
            }

            case ProjectionContentType.Song:
            {
                var song = SelectedSong?.SongId == snapshot.SourceId
                    ? SelectedSong
                    : SongResults.FirstOrDefault(candidate => candidate.SongId == snapshot.SourceId);
                return new ProjectedTodayEntry
                {
                    Kind = snapshot.ContentType,
                    SourceId = snapshot.SourceId,
                    ItemId = snapshot.ItemId,
                    Label = snapshot.Title,
                    Detail = snapshot.Subtitle,
                    Song = song is null ? null : new SongSearchResult(
                        song.SongId, snapshot.ItemId, song.Title, song.SourceFolder, song.FileName,
                        song.SourceFilePath, song.WarningSummary, snapshot.Subtitle, string.Empty)
                };
            }

            default:
            {
                var author = SelectedParagraph?.ParagraphId == snapshot.ItemId
                    ? CardLabels.Person(SelectedParagraph.AuthorDisplayName)
                    : string.Empty;
                var title = $"{snapshot.Title} §{snapshot.ItemNumber}";
                return new ProjectedTodayEntry
                {
                    Kind = snapshot.ContentType,
                    SourceId = snapshot.SourceId,
                    ItemId = snapshot.ItemId,
                    Label = string.IsNullOrWhiteSpace(author) ? title : $"{author} — {title}",
                    Detail = snapshot.SourceKey
                };
            }
        }
    }

    /// <summary>
    /// Puts a line of the column in the preview, as if the operator had picked it in the library.
    /// The church screen does not change; Enter projects it again. The caller selects the tab.
    /// </summary>
    public async Task<bool> OpenProjectedTodayAsync(ProjectedTodayEntry? entry)
    {
        if (entry?.ItemId is not { } itemId)
        {
            return false;
        }

        switch (entry.Kind)
        {
            case ProjectionContentType.Sermon:
                // Still in the open sermon: select it there, so the arrows go on from it.
                if (ParagraphResults.FirstOrDefault(paragraph => paragraph.ParagraphId == itemId) is { } open)
                {
                    SelectedParagraph = open;
                    StatusText = Loc.F("ProjectedToday_InPreview", entry.Label);
                    return true;
                }

                return await SelectSavedParagraphAsync(itemId) && SelectedParagraph?.ParagraphId == itemId;

            case ProjectionContentType.Bible when entry.Verse is { } verse:
                SelectBibleVerse(new BibleVerseResultViewModel(verse));
                StatusText = Loc.F("ProjectedToday_InPreview", entry.Label);
                return true;

            case ProjectionContentType.Song when entry.Song is { } song:
                if (SelectedSong?.SongId == song.SongId && SongSections.FirstOrDefault(section => section.SectionId == itemId) is { } section)
                {
                    SelectedSongSection = section;
                }
                else
                {
                    var result = new SongResultViewModel(song with { MatchedSectionId = itemId });
                    var index = SongResults.ToList().FindIndex(candidate => candidate.SongId == song.SongId);
                    if (index >= 0)
                    {
                        SongResults[index] = result;
                    }
                    else
                    {
                        SongResults.Insert(0, result);
                    }

                    SelectedSong = result;
                }

                StatusText = Loc.F("ProjectedToday_InPreview", entry.Label);
                return true;

            default:
                StatusText = Loc.F("ProjectedToday_Gone", entry.Label);
                return false;
        }
    }

    /// <summary>Enter on a line: show it again in the preview, then project it.</summary>
    public async Task ProjectAgainAsync(ProjectedTodayEntry? entry)
    {
        if (!await OpenProjectedTodayAsync(entry))
        {
            return;
        }

        if (entry!.Kind == ProjectionContentType.Song)
        {
            // The sections of a song that was not open load in the background.
            for (var wait = 0; wait < 40 && SelectedSongSection?.SectionId != entry.ItemId; wait++)
            {
                await Task.Delay(50);
            }

            if (SelectedSongSection?.SectionId != entry.ItemId)
            {
                StatusText = Loc.F("ProjectedToday_Gone", entry.Label);
                return;
            }
        }

        ProjectSelectedParagraph();
    }
}

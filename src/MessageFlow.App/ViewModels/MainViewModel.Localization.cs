using MessageFlow.App.Localization;
using MessageFlow.App.Themes;
using MessageFlow.Core.Localization;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using MessageFlow.App.Services;

namespace MessageFlow.App.ViewModels;

public sealed partial class MainViewModel
{
    private AppLanguage selectedUiLanguage = AppLanguages.Default;
    private bool suppressUiLanguageSave;
    private bool isLightTheme;
    private bool suppressThemeSave;
    private bool hasSermonContentForCurrentLanguage = true;
    private bool hasSongContentForCurrentLanguage = true;
    private int languageChangeVersion;

    private static readonly TimeSpan LanguageContentRetryDelay = TimeSpan.FromSeconds(2);

    public IReadOnlyList<AppLanguage> AvailableUiLanguages => AppLanguages.All;

    /// <summary>
    /// Language of the menus and messages only. Since 1.0.12 changing it never reloads, closes or
    /// empties what the operator is working on; the library language is <see cref="SelectedContentLanguage"/>.
    /// </summary>
    public AppLanguage SelectedUiLanguage
    {
        get => selectedUiLanguage;
        set
        {
            if (value is null || selectedUiLanguage == value)
            {
                return;
            }

            selectedUiLanguage = value;
            OnPropertyChanged();
            if (!suppressUiLanguageSave)
            {
                UiLanguagePreference.Save(value);
                Localizer.Instance.SetLanguage(value);
                App.LogStartupMessage($"Interface language changed to {value.Code} by the operator.");
                _ = RefreshInterfaceLanguageAsync(value);
            }
        }
    }

    private AppLanguage selectedContentLanguage = AppLanguages.Default;
    private bool suppressContentLanguageSave;

    /// <summary>Language of the sermons, Bible and songs shown and searched.</summary>
    public AppLanguage SelectedContentLanguage
    {
        get => selectedContentLanguage;
        set
        {
            if (value is null || selectedContentLanguage == value)
            {
                return;
            }

            var previousLanguage = selectedContentLanguage;
            selectedContentLanguage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ContentLanguageCode));
            if (!suppressContentLanguageSave)
            {
                ContentLanguagePreference.Save(value);
                App.LogStartupMessage($"Content language changed to {value.Code} by the operator.");
                _ = ApplyContentLanguageAsync(previousLanguage);
            }
        }
    }

    /// <summary>
    /// 1.0.13 phase 5: the one language selector, in Settings. It sets the menus and the library
    /// (sermons, Bible, songs) together.
    /// </summary>
    public AppLanguage SelectedLanguage
    {
        get => SelectedContentLanguage;
        set
        {
            if (value is null)
            {
                return;
            }

            SelectedUiLanguage = value;
            SelectedContentLanguage = value;
            OnPropertyChanged();
        }
    }

    /// <summary>New menu language: labels and lists of choices are rewritten, content stays.</summary>
    private async Task RefreshInterfaceLanguageAsync(AppLanguage language)
    {
        try
        {
            RebuildProjectionFontSizes();
            RefreshProjectionDisplayOptions();
            RefreshLocalizedProperties();
            await RefreshFilterOptionsPreservingSelectionAsync();
            StatusText = Loc.F("Lang_Changed", language.NativeName);
        }
        catch (Exception ex)
        {
            App.LogStartupError($"Refreshing labels for {language.Code} failed; content was not touched.", ex);
        }
    }

    public bool IsLightTheme
    {
        get => isLightTheme;
        set
        {
            if (isLightTheme == value)
            {
                return;
            }

            isLightTheme = value;
            OnPropertyChanged();
            AppTheme.Apply(value);
            if (!suppressThemeSave)
            {
                UiThemePreference.Save(value);
                StatusText = value ? Loc.T("Theme_Enabled") : Loc.T("Theme_Disabled");
            }
        }
    }

    public string ContentLanguageCode => SelectedContentLanguage.ContentLanguageCode;

    public bool HasSermonContentForCurrentLanguage
    {
        get => hasSermonContentForCurrentLanguage;
        private set
        {
            if (SetProperty(ref hasSermonContentForCurrentLanguage, value))
            {
                OnPropertyChanged(nameof(SermonEmptyStateTitle));
                OnPropertyChanged(nameof(SermonEmptyStateDetail));
            }
        }
    }

    public bool HasSongContentForCurrentLanguage
    {
        get => hasSongContentForCurrentLanguage;
        private set
        {
            if (SetProperty(ref hasSongContentForCurrentLanguage, value))
            {
                OnPropertyChanged(nameof(SongEmptyStateTitle));
                OnPropertyChanged(nameof(SongEmptyStateDetail));
            }
        }
    }

    public string SermonEmptyStateTitle =>
        HasSermonContentForCurrentLanguage
            ? Loc.T("Sermon_ReadyToSearch")
            : Loc.F("Sermon_NoContentForLanguage", SelectedContentLanguage.NativeName);

    public string SermonEmptyStateDetail =>
        HasSermonContentForCurrentLanguage
            ? Loc.T("Sermon_SearchHint")
            : Loc.F("Sermon_NoContentForLanguageDetail", SelectedContentLanguage.NativeName);

    public string SongEmptyStateTitle =>
        IsChurchSongsOnly
            ? Loc.T(ChurchIndex.Songs.Count == 0 ? "ChurchSong_NoneYet" : "Status_NoSongsFound")
        : HasSongContentForCurrentLanguage
            ? Loc.T("Song_ReadyToSearch")
            : Loc.F("Song_NoContentForLanguage", SelectedContentLanguage.NativeName);

    public string SongEmptyStateDetail =>
        IsChurchSongsOnly
            ? Loc.T(ChurchIndex.Songs.Count == 0 ? "ChurchSong_NoneYetDetail" : "Song_SearchHintShort")
        : HasSongContentForCurrentLanguage
            ? Loc.T("Song_SearchHintShort")
            : Loc.F("Song_NoContentForLanguageDetail", SelectedContentLanguage.NativeName);

    private void InitializeUiLanguage()
    {
        suppressUiLanguageSave = true;
        try
        {
            selectedUiLanguage = Localizer.Instance.CurrentLanguage;
            OnPropertyChanged(nameof(SelectedUiLanguage));
        }
        finally
        {
            suppressUiLanguageSave = false;
        }

        selectedContentLanguage = ContentLanguagePreference.Load();
        OnPropertyChanged(nameof(SelectedContentLanguage));
        OnPropertyChanged(nameof(ContentLanguageCode));

        RebuildProjectionFontSizes();
        Localizer.Instance.LanguageChanged += (_, _) => RefreshLocalizedProperties();
    }

    private void InitializeUiTheme()
    {
        suppressThemeSave = true;
        try
        {
            IsLightTheme = UiThemePreference.LoadIsLight();
        }
        finally
        {
            suppressThemeSave = false;
        }
    }

    /// <summary>
    /// Switches the library content to the newly selected language as a unit. The UI strings
    /// have already switched; if the content cannot be loaded even after one retry, everything
    /// — selector, saved preference, UI strings and content — goes back to the previous language,
    /// so the operator never sees Year filters or status text in one language and the rest of
    /// the window in another.
    /// </summary>
    private async Task ApplyContentLanguageAsync(AppLanguage previousLanguage)
    {
        var version = ++languageChangeVersion;
        var requestedLanguage = SelectedContentLanguage;

        ResetContentForLanguageChange();
        var failure = await TryLoadLanguageContentAsync();
        if (version != languageChangeVersion)
        {
            // The operator picked another language meanwhile; that change now owns the window.
            return;
        }

        if (failure is null)
        {
            LogLanguageContentLoaded();
            QueueSearchForCurrentMode();
            StatusText = Loc.F("Lang_Changed", requestedLanguage.NativeName);
            return;
        }

        App.LogStartupError(
            $"Language change to {requestedLanguage.Code} failed after a retry; " +
            $"reverting fully to {previousLanguage.Code}.",
            failure);

        suppressContentLanguageSave = true;
        try
        {
            SelectedContentLanguage = previousLanguage;
        }
        finally
        {
            suppressContentLanguageSave = false;
        }

        ContentLanguagePreference.Save(previousLanguage);

        ResetContentForLanguageChange();
        var revertFailure = await TryLoadLanguageContentAsync();
        if (version != languageChangeVersion)
        {
            return;
        }

        if (revertFailure is null)
        {
            LogLanguageContentLoaded();
        }
        else
        {
            App.LogStartupError(
                $"Restoring {previousLanguage.Code} content after the failed language change also failed; " +
                "library lists may stay empty until the language is selected again or the app restarts.",
                revertFailure);
        }

        QueueSearchForCurrentMode();
        StatusText = Loc.F("Lang_ChangeFailed", requestedLanguage.NativeName);
    }

    /// <summary>
    /// Runs the full content load, and once more after a short pause if it fails. Each attempt
    /// reloads everything from the start, so a success always leaves every list consistent.
    /// Returns the final failure, or null on success.
    /// </summary>
    private async Task<Exception?> TryLoadLanguageContentAsync()
    {
        try
        {
            await LoadLanguageContentAsync();
            return null;
        }
        catch (Exception ex)
        {
            App.LogStartupError($"Loading {ContentLanguageCode} content failed; retrying once.", ex);
        }

        await Task.Delay(LanguageContentRetryDelay);

        try
        {
            await LoadLanguageContentAsync();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task LoadLanguageContentAsync()
    {
        await RefreshContentAvailabilityAsync();
        await RefreshFilterOptionsPreservingSelectionAsync();
        await LoadFavoritesAsync();
        await LoadProjectionHistoryAsync();
        await LoadBibleTranslationsAsync();
    }

    private void LogLanguageContentLoaded()
    {
        App.LogStartupMessage(
            $"Content language now {SelectedContentLanguage.Code}, interface {SelectedUiLanguage.Code} " +
            $"(content={ContentLanguageCode}, bible={SelectedContentLanguage.BibleLanguageName}/" +
            $"{SelectedContentLanguage.PreferredBibleAbbreviation}): " +
            $"sermonsAvailable={HasSermonContentForCurrentLanguage}, " +
            $"bibleTranslations={BibleTranslations.Count}, " +
            $"selectedBible={SelectedBibleTranslation?.Abbreviation ?? "(none)"}.");
    }

    private void QueueSearchForCurrentMode()
    {
        if (IsBibleMode)
        {
            QueueBibleSearch();
        }
        else if (IsSongsMode)
        {
            QueueSongSearch();
        }
        else
        {
            QueueSearch();
        }
    }

    private void ResetContentForLanguageChange()
    {
        if (IsSermonReadingMode)
        {
            IsSermonReadingMode = false;
            focusedSermonId = null;
            focusedSermon = null;
            focusedSermonParagraphs = [];
        }

        ClearSelectedSong();
        selectedSermon = null;
        OnPropertyChanged(nameof(SelectedSermon));
        selectedParagraph = null;
        OnPropertyChanged(nameof(SelectedParagraph));
        SelectedBibleVerse = null;
        SelectedBibleNavigationItem = null;
        SetResults([], isSermonBrowseMode: false);
        SongResults.Clear();
        SongSections.Clear();
        RebuildProjectionFontSizes();
        RefreshProjectionDisplayOptions();
        RefreshLocalizedProperties();
    }

    private async Task RefreshContentAvailabilityAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var language = ContentLanguageCode;

        HasSermonContentForCurrentLanguage = await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.Language == language)
            .Where(sermon => ShowBrotherFrankLibrary ||
                             ((sermon.ContentSource == null ||
                               (!EF.Functions.Like(sermon.ContentSource.Name, "%frank%") &&
                                !EF.Functions.Like(sermon.ContentSource.DisplayName, "%frank%"))) &&
                              (sermon.Author == null ||
                               (!EF.Functions.Like(sermon.Author.FullName, "%frank%") &&
                                !EF.Functions.Like(sermon.Author.DisplayName, "%frank%")))))
            .AnyAsync();

        HasSongContentForCurrentLanguage = await dbContext.Songs
            .AsNoTracking()
            .AnyAsync(song => song.IsActive && song.Language == language);
    }

    private void RebuildProjectionFontSizes()
    {
        // 1.0.13: S / M / L / XL scale the base size of ProjectionSizeRule; the sizes shown are
        // those of a 1080-line screen. The choice is kept between sessions.
        var selectedKey = SelectedProjectionFontSize?.Key ?? ProjectionSizePreference.Load();
        var medium = ProjectionSizeRule.BaseFontSize(1080);
        var labels = new Dictionary<string, string>
        {
            ["S"] = Loc.T("Font_Small"),
            ["M"] = Loc.T("Font_Medium"),
            ["L"] = Loc.T("Font_Large"),
            ["XL"] = Loc.T("Font_ExtraLarge")
        };
        loadingProjectionSizes = true;
        try
        {
            ProjectionFontSizes.Clear();
            foreach (var (key, factor) in ProjectionSizeRule.Presets)
            {
                var size = Math.Round(medium * factor);
                ProjectionFontSizes.Add(new ProjectionFontSizeOption(labels[key], size, Math.Round(size * ProjectionSizeRule.LineHeightFactor))
                {
                    Key = key,
                    Factor = factor
                });
            }

            SelectedProjectionFontSize = ProjectionFontSizes.FirstOrDefault(option => option.Key == selectedKey) ??
                                         ProjectionFontSizes.First(option => option.Key == "M");
        }
        finally
        {
            loadingProjectionSizes = false;
        }
    }

    private void RefreshLocalizedProperties()
    {
        RaiseBiblePhraseProperties();
        OnPropertyChanged(nameof(ProjectedTodayHeaderText));
        OnPropertyChanged(nameof(SermonReadingHeader));
        OnPropertyChanged(nameof(CenterPanelTitle));
        OnPropertyChanged(nameof(RightPanelTitle));
        OnPropertyChanged(nameof(LibraryCountText));
        OnPropertyChanged(nameof(SermonBrowseCapNotice));
        OnPropertyChanged(nameof(ShowAllBrowseResultsText));
        OnPropertyChanged(nameof(PreviewHeader));
        OnPropertyChanged(nameof(PreviewMeta));
        OnPropertyChanged(nameof(SelectedParagraphHeader));
        OnPropertyChanged(nameof(SelectedParagraphMeta));
        OnPropertyChanged(nameof(FavoriteButtonText));
        OnPropertyChanged(nameof(PreviousButtonText));
        OnPropertyChanged(nameof(NextButtonText));
        OnPropertyChanged(nameof(CurrentBibleTranslationDisplay));
        OnPropertyChanged(nameof(SelectedBibleVersionShortDisplay));
        OnPropertyChanged(nameof(CurrentBibleVerseCountDisplay));
        OnPropertyChanged(nameof(ProjectionStatusText));
        OnPropertyChanged(nameof(SermonEmptyStateTitle));
        OnPropertyChanged(nameof(SermonEmptyStateDetail));
        OnPropertyChanged(nameof(SongEmptyStateTitle));
        OnPropertyChanged(nameof(SongEmptyStateDetail));
    }
}

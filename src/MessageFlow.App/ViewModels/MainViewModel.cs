using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using MessageFlow.App.Localization;
using MessageFlow.Core.Localization;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Services;
using MessageFlow.Core.Bible;
using MessageFlow.Core.ContentSources;
using MessageFlow.Core.Sermons;
using MessageFlow.Data;
using MessageFlow.Importer;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace MessageFlow.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    internal const int SearchDebounceMilliseconds = 200;
    internal const int BibleSearchDebounceMilliseconds = SearchDebounceMilliseconds;
    internal const int SermonWithinSearchDebounceMilliseconds = SearchDebounceMilliseconds;
    /// <summary>
    /// Brother Frank library is enabled and displayed alongside Brother Branham.
    /// </summary>
    private static readonly bool ShowBrotherFrankLibrary = true;

    /// <summary>
    /// Stable content source names for the two literature libraries. Matching on these rather
    /// than on row ids or display labels keeps the filter working if a library is renamed.
    /// </summary>
    private const string BranhamSourceName = "brother_branham";

    private const string FrankSourceName = "brother_frank";

    /// <summary>
    /// How many documents an empty-search library browse lists before the operator asks for the
    /// rest. It matches the 200-result cap of text search. Listing all 1,203 Brother Branham
    /// documents costs about three seconds of UI time on every library switch, while the query
    /// itself is cheap, so the full list is still fetched and only the display is capped. Text
    /// search always queries the database directly and never looks at this list.
    /// </summary>
    private const int SermonBrowseDisplayLimit = 200;

    public const int MinProjectionFontScaleStep = -6;
    public const int MaxProjectionFontScaleStep = 6;
    public const double ProjectionFontScaleStepRatio = 0.05;
    private const double ProjectionFontAdjustmentStep = 2;
    private const double MinimumProjectionFontAdjustment = -24;
    private const double MaximumProjectionFontAdjustment = 24;
    private const double MinimumSermonProjectionFontAdjustment = -12;
    private const double MaximumSermonProjectionFontAdjustment = 10;
    private readonly IServiceScopeFactory scopeFactory;

    /// <summary>Content source ids of the two libraries in the current content language.</summary>
    private int? branhamSourceId;

    private int? frankSourceId;

    private CancellationTokenSource? searchDebounce;
    private CancellationTokenSource? bibleSearchDebounce;
    private CancellationTokenSource? songSearchDebounce;
    private CancellationTokenSource? sermonWithinSearchDebounce;
    private int searchRequestVersion;
    private int bibleSearchRequestVersion;
    private int songSearchRequestVersion;
    private int sermonWithinSearchRequestVersion;
    private int sourceDetailsRequestVersion;
    private string searchText = string.Empty;
    private FilterOption? selectedAuthor;
    private FilterOption? selectedSourceFilter;
    private FilterOption? selectedYear;
    private SermonResultViewModel? selectedSermon;
    private ParagraphResultViewModel? selectedParagraph;
    private SongResultViewModel? selectedSong;
    private SongSectionViewModel? selectedSongSection;
    private SavedParagraphViewModel? selectedFavoriteParagraph;
    private BibleFavoriteVerseViewModel? selectedBibleFavoriteVerse;
    private SavedParagraphViewModel? selectedHistoryParagraph;
    private ContentSourceViewModel? selectedContentSource;
    private ProjectionDisplayOption? selectedProjectionDisplayOption;
    private BibleTranslationOption? selectedBibleTranslation;
    private BibleVerseResultViewModel? selectedBibleVerse;
    private BibleNavigationItemViewModel? selectedBibleNavigationItem;
    private SourceDiagnosticsViewModel selectedSourceDetails = SourceDiagnosticsViewModel.None;
    /// <summary>A- / A+ steps of the text on the projector now.</summary>
    private int projectionFontScaleStep;

    /// <summary>A- / A+ steps asked for the next slide; null = nothing asked (automatic size).</summary>
    private int? nextProjectionFontScaleStep;
    private int projectionPageIndex;
    private int projectionPageCount;
    private ProjectedContentSnapshot? activeProjectionContent;
    private string bibleSearchText = string.Empty;
    private string songSearchText = string.Empty;
    private string sermonWithinSearchText = string.Empty;
    private string sermonWithinSearchStatus = Loc.T("Sermon_FindInSelected");
    private string statusText = Loc.T("Status_Ready");
    private string? latestBackupPath;
    private int currentBibleVerseCount;
    private bool isProjectionOpen;
    private bool isSearching;
    private bool isDatabaseOperationRunning;
    private bool isBibleAvailable;
    private bool isBibleMode;
    private bool isSongsMode;
    private bool isSermonWorkspaceActive = true;
    private bool selectedBibleVerseIsFavorite;
    private bool showTestSourcesInManageSources;
    private bool suppressBibleSearchQueue;
    private bool isSermonBrowseMode;
    private bool isSermonReadingMode;
    private int? focusedSermonId;
    private SermonResultViewModel? focusedSermon;
    private bool suppressProjectionDisplayPreferenceSave;
    private bool suppressSermonSelectionRefresh;
    private bool showAllBrowseResults;
    private int resultCount;
    private List<ParagraphResultViewModel> allParagraphResults = [];
    private List<ParagraphResultViewModel> focusedSermonParagraphs = [];
    private List<ParagraphResultViewModel> sermonWithinMatches = [];

    /// <summary>1.0.14: the paragraphs whose found words are highlighted.</summary>
    private List<ParagraphResultViewModel> markedParagraphs = [];

    /// <summary>1.0.14: the paragraph the operator was on before typing, and the one the find bar chose itself.</summary>
    private int? findAnchorParagraphId;
    private int? findChosenParagraphId;
    private IReadOnlyList<PrintedNumberChoice> printedNumberChoices = [];
    private string sermonWithinSearchAppliedText = string.Empty;
    private int? sermonWithinSearchAppliedSermonId;
    private int sermonWithinMatchIndex = -1;
    private string projectionOpenDisplayText = "Primary Display";

    internal IServiceScopeFactory ScopeFactory => scopeFactory;

    public MainViewModel(IServiceScopeFactory scopeFactory)
    {
        this.scopeFactory = scopeFactory;

        AuthorFilters.Add(new FilterOption(null, Loc.T("Filter_AllAuthors")));
        SourceFilters.Add(new FilterOption(null, Loc.T("Filter_AllSources")));
        YearFilters.Add(new FilterOption(null, Loc.T("Filter_AllYears")));
        selectedAuthor = AuthorFilters[0];
        selectedSourceFilter = SourceFilters[0];
        selectedYear = YearFilters[0];

        PreviousParagraphCommand = new RelayCommand(SelectPreviousParagraph, CanNavigatePreviousCurrentSelection);
        NextParagraphCommand = new RelayCommand(SelectNextParagraph, CanNavigateNextCurrentSelection);
        CopyCommand = new RelayCommand(CopySelectedParagraph, CanUseCurrentSelection);
        ProjectCommand = new RelayCommand(ProjectSelectedParagraph, CanUseCurrentSelection);
        ToggleFavoriteCommand = new RelayCommand(ToggleFavorite, CanUseCurrentSelection);
        ClearSearchCommand = new RelayCommand(ClearSearch);
        BibleSearchCommand = new RelayCommand(
            () => _ = SearchBibleAsync(),
            () => IsBibleAvailable && !IsSearching);
        ProjectFavoriteCommand = new RelayCommand<SavedParagraphViewModel>(
            item => _ = ProjectSavedParagraphAsync(item),
            item => item is not null);
        RemoveFavoriteCommand = new RelayCommand<SavedParagraphViewModel>(
            item => _ = RemoveSavedFavoriteAsync(item),
            item => item is not null && !IsDatabaseOperationRunning);
        ProjectBibleFavoriteCommand = new RelayCommand<BibleFavoriteVerseViewModel>(
            item => _ = ProjectBibleFavoriteAsync(item),
            item => item is not null);
        CopyBibleFavoriteCommand = new RelayCommand<BibleFavoriteVerseViewModel>(
            CopyBibleFavorite,
            item => item is not null);
        RemoveBibleFavoriteCommand = new RelayCommand<BibleFavoriteVerseViewModel>(
            item => _ = RemoveBibleFavoriteAsync(item),
            item => item is not null && !IsDatabaseOperationRunning);
        ProjectHistoryCommand = new RelayCommand<SavedParagraphViewModel>(
            item => _ = ProjectSavedParagraphAsync(item),
            item => item is not null);
        BackupDatabaseCommand = new RelayCommand(
            () => _ = BackupDatabaseAsync(),
            () => !IsDatabaseOperationRunning);
        RestoreDatabaseCommand = new RelayCommand(
            () => _ = RestoreDatabaseAsync(),
            () => !IsDatabaseOperationRunning);
        OpenBackupFolderCommand = new RelayCommand(
            OpenLatestBackupFolder,
            CanOpenLatestBackupFolder);
        AddNewSourceCommand = new RelayCommand(
            () => _ = AddNewSourceAsync(),
            () => !IsDatabaseOperationRunning);
        ManageSourcesCommand = new RelayCommand(
            ShowManageSources,
            () => !IsDatabaseOperationRunning);
        ImportSourceCommand = new RelayCommand(
            () => _ = ImportSelectedSourceAsync(),
            () => SelectedContentSource is not null && !IsDatabaseOperationRunning);
        RepairSourceMetadataCommand = new RelayCommand(
            () => _ = RepairSelectedSourceMetadataAsync(),
            () => SelectedContentSource is not null && !IsDatabaseOperationRunning);
        RebuildSermonSearchIndexCommand = new RelayCommand(
            () => _ = RebuildSermonSearchIndexAsync(),
            () => !IsDatabaseOperationRunning);
        ImportBibleCommand = new RelayCommand(
            () => _ = ImportBibleAsync(),
            () => !IsDatabaseOperationRunning);
        ClearHistoryCommand = new RelayCommand(
            () => _ = ClearHistoryAsync(),
            () => !IsDatabaseOperationRunning && ProjectionHistoryItems.Count > 0);
        VerifyProductionDataCommand = new RelayCommand(
            () => _ = VerifyProductionDataAsync(),
            () => !IsDatabaseOperationRunning);
        CleanupTestDataCommand = new RelayCommand(
            () => _ = CleanupTestDataAsync(),
            () => !IsDatabaseOperationRunning);
        CleanupBrotherFrankCircularLettersCommand = new RelayCommand(
            () => _ = CleanupBrotherFrankCircularLettersAsync(),
            () => !IsDatabaseOperationRunning);
        TestProjectionDisplayCommand = new RelayCommand(
            RequestProjectionDisplayTest,
            () => !IsDatabaseOperationRunning);
        OpenProjectionPreviewCommand = new RelayCommand(
            RequestProjectionPreview,
            CanUseCurrentSelection);
        RefreshProjectionDisplaysCommand = new RelayCommand(RefreshProjectionDisplayOptions);
        DecreaseProjectionTextSizeCommand = new RelayCommand(
            DecreaseProjectionTextSize,
            () => NextProjectionFontScaleStep > MinProjectionFontScaleStep);
        IncreaseProjectionTextSizeCommand = new RelayCommand(
            IncreaseProjectionTextSize,
            () => NextProjectionFontScaleStep < MaxProjectionFontScaleStep);
        ResetProjectionTextSizeCommand = new RelayCommand(ResetProjectionTextSize);
        PreviousProjectionPageCommand = new RelayCommand(
            RequestPreviousProjectionPage,
            () => HasProjectionPages && projectionPageIndex > 0);
        NextProjectionPageCommand = new RelayCommand(
            RequestNextProjectionPage,
            () => HasProjectionPages && projectionPageIndex < projectionPageCount - 1);
        PreviousSermonWithinMatchCommand = new RelayCommand(
            () => _ = SelectPreviousSermonWithinMatchAsync(),
            CanNavigateSermonWithinMatches);
        ChoosePrintedNumberCommand = new RelayCommand<PrintedNumberChoice>(ChoosePrintedNumber);
        NextSermonWithinMatchCommand = new RelayCommand(
            () => _ = SelectNextSermonWithinMatchAsync(),
            CanNavigateSermonWithinMatches);
        ClearSermonWithinSearchCommand = new RelayCommand(ClearSermonWithinSearch);
        OpenSermonCommand = new RelayCommand<SermonResultViewModel>(
            sermon => _ = OpenSermonAsync(sermon),
            sermon => sermon is not null && !IsSermonReadingMode);
        BackToSermonSearchResultsCommand = new RelayCommand(
            BackToSermonSearchResults,
            () => IsSermonReadingMode);
        // The library pills drive the source filter. Source and author expressed the same axis -
        // every source belongs to exactly one author - so the operator now picks a library once.
        SelectAllSourcesCommand = new RelayCommand(() =>
        {
            SelectedSourceFilter = SourceFilters.FirstOrDefault(option => option.Value is null)
                                   ?? SourceFilters.FirstOrDefault();
        });
        SelectBranhamSourceCommand = new RelayCommand(() => SelectLibraryByName(BranhamSourceName));
        SelectFrankSourceCommand = new RelayCommand(() => SelectLibraryByName(FrankSourceName));
        ShowAllBrowseResultsCommand = new RelayCommand(ShowAllBrowseResults);

        InitializeUiLanguage();
        InitializeUiTheme();
        RefreshProjectionDisplayOptions();

        ParagraphResults.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsParagraphResultsEmpty));
        FavoriteParagraphs.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsFavoritesEmpty));
            OnPropertyChanged(nameof(HasFavorites));
            OnPropertyChanged(nameof(IsSermonFavoritesEmpty));
        };
        BibleFavoriteVerses.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsFavoritesEmpty));
            OnPropertyChanged(nameof(HasFavorites));
            OnPropertyChanged(nameof(IsBibleFavoritesEmpty));
        };
        ProjectionHistoryItems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsProjectionHistoryEmpty));
            ClearHistoryCommand.RaiseCanExecuteChanged();
        };
        BibleResults.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(LibraryCountText));
        };
        BibleTranslations.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasSingleBibleTranslation));
            OnPropertyChanged(nameof(HasMultipleBibleTranslations));
            OnPropertyChanged(nameof(SelectedBibleVersionShortDisplay));
        };
        BibleNavigationItems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsBibleResultsEmpty));
            OnPropertyChanged(nameof(LibraryCountText));
        };
        SongResults.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsSongResultsEmpty));
            OnPropertyChanged(nameof(LibraryCountText));
        };
        SongSections.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsSongSectionsEmpty));
        };
    }

    public event Action? ProjectRequested;

    public event Action? ProjectionTestRequested;

    public event Action? ProjectionPreviewRequested;

    public event Action? PreviousProjectionPageRequested;

    public event Action? NextProjectionPageRequested;

    public ObservableCollection<FilterOption> AuthorFilters { get; } = [];

    public ObservableCollection<FilterOption> SourceFilters { get; } = [];

    public ObservableCollection<FilterOption> YearFilters { get; } = [];

    // Browsing a library fills this with well over a thousand documents at once, so it replaces its
    // contents in one notification rather than adding item by item. See SetResults.
    public BulkObservableCollection<SermonResultViewModel> SermonResults { get; } = [];

    public BulkObservableCollection<ParagraphResultViewModel> ParagraphResults { get; } = [];

    public ObservableCollection<SavedParagraphViewModel> FavoriteParagraphs { get; } = [];

    public ObservableCollection<BibleFavoriteVerseViewModel> BibleFavoriteVerses { get; } = [];

    public ObservableCollection<SavedParagraphViewModel> ProjectionHistoryItems { get; } = [];

    public ObservableCollection<ContentSourceViewModel> ContentSources { get; } = [];

    public ObservableCollection<ContentSourceViewModel> ManageableContentSources { get; } = [];

    public ObservableCollection<ProjectionDisplayOption> ProjectionDisplayOptions { get; } = [];

    public ObservableCollection<BibleTranslationOption> BibleTranslations { get; } = [];

    public BulkObservableCollection<BibleVerseResultViewModel> BibleResults { get; } = [];

    public BulkObservableCollection<BibleNavigationItemViewModel> BibleNavigationItems { get; } = [];

    public ObservableCollection<SongResultViewModel> SongResults { get; } = [];

    public ObservableCollection<SongSectionViewModel> SongSections { get; } = [];


    public RelayCommand PreviousParagraphCommand { get; }

    /// <summary>Set by the keyboard "previous" so the projector opens that content on its last screen.</summary>
    public PreviousScreenRequest PreviousScreen { get; } = new();

    public RelayCommand NextParagraphCommand { get; }

    public RelayCommand CopyCommand { get; }

    public RelayCommand ProjectCommand { get; }

    public RelayCommand ToggleFavoriteCommand { get; }

    public RelayCommand ClearSearchCommand { get; }

    public RelayCommand BibleSearchCommand { get; }

    public RelayCommand<SavedParagraphViewModel> ProjectFavoriteCommand { get; }

    public RelayCommand<SavedParagraphViewModel> RemoveFavoriteCommand { get; }

    public RelayCommand<BibleFavoriteVerseViewModel> ProjectBibleFavoriteCommand { get; }

    public RelayCommand<BibleFavoriteVerseViewModel> CopyBibleFavoriteCommand { get; }

    public RelayCommand<BibleFavoriteVerseViewModel> RemoveBibleFavoriteCommand { get; }

    public RelayCommand<SavedParagraphViewModel> ProjectHistoryCommand { get; }

    public RelayCommand BackupDatabaseCommand { get; }

    public RelayCommand RestoreDatabaseCommand { get; }

    public RelayCommand OpenBackupFolderCommand { get; }

    public RelayCommand AddNewSourceCommand { get; }

    public RelayCommand ManageSourcesCommand { get; }

    public RelayCommand ImportSourceCommand { get; }

    public RelayCommand RepairSourceMetadataCommand { get; }

    public RelayCommand RebuildSermonSearchIndexCommand { get; }

    public RelayCommand ImportBibleCommand { get; }

    public RelayCommand ClearHistoryCommand { get; }

    public RelayCommand VerifyProductionDataCommand { get; }

    public RelayCommand CleanupTestDataCommand { get; }

    public RelayCommand CleanupBrotherFrankCircularLettersCommand { get; }

    public RelayCommand TestProjectionDisplayCommand { get; }

    public RelayCommand OpenProjectionPreviewCommand { get; }

    public RelayCommand RefreshProjectionDisplaysCommand { get; }

    public RelayCommand DecreaseProjectionTextSizeCommand { get; }

    public RelayCommand IncreaseProjectionTextSizeCommand { get; }

    public RelayCommand ResetProjectionTextSizeCommand { get; }

    public RelayCommand PreviousProjectionPageCommand { get; }

    public RelayCommand NextProjectionPageCommand { get; }

    public RelayCommand PreviousSermonWithinMatchCommand { get; }

    public RelayCommand NextSermonWithinMatchCommand { get; }

    public RelayCommand<PrintedNumberChoice> ChoosePrintedNumberCommand { get; }

    public RelayCommand ClearSermonWithinSearchCommand { get; }

    public RelayCommand<SermonResultViewModel> OpenSermonCommand { get; }

    public RelayCommand BackToSermonSearchResultsCommand { get; }

    public RelayCommand SelectAllSourcesCommand { get; }

    public RelayCommand SelectBranhamSourceCommand { get; }

    public RelayCommand SelectFrankSourceCommand { get; }

    public RelayCommand ShowAllBrowseResultsCommand { get; }

    public bool IsAllSourcesSelected => SelectedSourceFilter?.Value is null;

    public bool IsBranhamSourceSelected => IsLibrarySelected(BranhamSourceName);

    public bool IsFrankSourceSelected => IsLibrarySelected(FrankSourceName);

    /// <summary>
    /// True when the Brother Frank library holds content in the current content language.
    /// The pill is hidden otherwise, so a language with no Brother Frank material never offers
    /// a library that would always come back empty.
    /// </summary>
    public bool HasFrankLibraryForCurrentLanguage => FindLibraryOption(FrankSourceName) is not null;

    public bool HasBranhamLibraryForCurrentLanguage => FindLibraryOption(BranhamSourceName) is not null;

    /// <summary>
    /// Libraries are matched by the content source's stable <c>Name</c> rather than by row id or
    /// by searching the display label for "Frank", so renaming a library cannot break the filter.
    /// Resolved while the source filters load, and null when the library holds nothing in the
    /// current content language.
    /// </summary>
    private FilterOption? FindLibraryOption(string sourceName)
    {
        var sourceId = string.Equals(sourceName, BranhamSourceName, StringComparison.OrdinalIgnoreCase)
            ? branhamSourceId
            : frankSourceId;

        return sourceId is null
            ? null
            : SourceFilters.FirstOrDefault(option => option.Value == sourceId);
    }

    private bool IsLibrarySelected(string sourceName)
    {
        var selectedId = SelectedSourceFilter?.Value;
        return selectedId is not null && FindLibraryOption(sourceName)?.Value == selectedId;
    }

    private void SelectLibraryByName(string sourceName)
    {
        var option = FindLibraryOption(sourceName);
        if (option is not null)
        {
            SelectedSourceFilter = option;
        }
    }

    private void RaiseLibrarySelectionChanged()
    {
        OnPropertyChanged(nameof(IsAllSourcesSelected));
        OnPropertyChanged(nameof(IsBranhamSourceSelected));
        OnPropertyChanged(nameof(IsFrankSourceSelected));
        OnPropertyChanged(nameof(HasFrankLibraryForCurrentLanguage));
        OnPropertyChanged(nameof(HasBranhamLibraryForCurrentLanguage));
        OnPropertyChanged(nameof(OpenDocumentButtonText));
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value))
            {
                OnPropertyChanged(nameof(SermonHighlightQuery));
                OnPropertyChanged(nameof(PreviewHighlightQuery));
                ExitSermonReadingModeForGlobalSearch();
                QueueSearch();
            }
        }
    }

    public FilterOption? SelectedAuthor
    {
        get => selectedAuthor;
        set
        {
            if (SetProperty(ref selectedAuthor, value))
            {
                ExitSermonReadingModeForGlobalSearch();
                _ = RefreshYearFiltersForAuthorAsync(selectedAuthor?.Value);
                QueueSearch();
            }
        }
    }

    public FilterOption? SelectedSourceFilter
    {
        get => selectedSourceFilter;
        set
        {
            if (SetProperty(ref selectedSourceFilter, value))
            {
                OnPropertyChanged(nameof(CenterPanelTitle));
                RaiseLibrarySelectionChanged();
                ExitSermonReadingModeForGlobalSearch();
                QueueSearch();
                _ = RefreshYearFiltersForSelectedSourceAsync(selectedSourceFilter?.Value);
            }
        }
    }

    public FilterOption? SelectedYear
    {
        get => selectedYear;
        set
        {
            if (SetProperty(ref selectedYear, value))
            {
                ExitSermonReadingModeForGlobalSearch();
                QueueSearch();
            }
        }
    }

    public SermonResultViewModel? SelectedSermon
    {
        get => selectedSermon;
        set
        {
            if (SetProperty(ref selectedSermon, value))
            {
                OnPropertyChanged(nameof(OpenDocumentButtonText));
                if (!isSermonReadingMode)
                {
                    ClearSermonWithinSearch(resetText: true);
                    if (!suppressSermonSelectionRefresh)
                    {
                        RefreshParagraphResultsForSelectedSermon();
                    }
                }
            }
        }
    }

    public string SermonWithinSearchText
    {
        get => sermonWithinSearchText;
        set
        {
            if (SetProperty(ref sermonWithinSearchText, value))
            {
                OnPropertyChanged(nameof(IsThisSermonScope));
                OnPropertyChanged(nameof(SermonHighlightQuery));
                OnPropertyChanged(nameof(PreviewHighlightQuery));
                QueueSermonWithinSearch();
            }
        }
    }

    public string SermonWithinSearchStatus
    {
        get => sermonWithinSearchStatus;
        private set => SetProperty(ref sermonWithinSearchStatus, value);
    }

    public ParagraphResultViewModel? SelectedParagraph
    {
        get => selectedParagraph;
        set
        {
            if (SetProperty(ref selectedParagraph, value))
            {
                if (value is not null && selectedBibleVerse is not null)
                {
                    selectedBibleVerse = null;
                    selectedBibleVerseIsFavorite = false;
                    OnPropertyChanged(nameof(SelectedBibleVerse));
                }

                if (value is not null)
                {
                    ClearSelectedSong();
                }

                if (value is not null)
                {
                    IsBibleMode = false;
                    IsSongsMode = false;
                }

                OnPropertyChanged(nameof(SelectedParagraphHeader));
                OnPropertyChanged(nameof(SelectedParagraphMeta));
                OnPropertyChanged(nameof(PreviewHeader));
                OnPropertyChanged(nameof(PreviewMeta));
                OnPropertyChanged(nameof(PreviewText));
                OnPropertyChanged(nameof(PreviewMatchRanges));
                OnPropertyChanged(nameof(NextParagraphPreview));
                OnPropertyChanged(nameof(ProjectionParagraphTitle));
                OnPropertyChanged(nameof(ProjectionParagraphNumber));
                OnPropertyChanged(nameof(SelectedParagraphText));
                OnPropertyChanged(nameof(FavoriteButtonText));
                _ = RefreshSelectedFavoriteStateAsync(value?.ParagraphId);

                RaiseCommandStates();
            }
        }
    }

    public SavedParagraphViewModel? SelectedFavoriteParagraph
    {
        get => selectedFavoriteParagraph;
        set
        {
            if (SetProperty(ref selectedFavoriteParagraph, value) && value is not null)
            {
                _ = SelectSavedParagraphAsync(value.ParagraphId);
            }
        }
    }

    public BibleFavoriteVerseViewModel? SelectedBibleFavoriteVerse
    {
        get => selectedBibleFavoriteVerse;
        set
        {
            if (SetProperty(ref selectedBibleFavoriteVerse, value) && value is not null)
            {
                SelectBibleFavorite(value);
            }
        }
    }

    public SavedParagraphViewModel? SelectedHistoryParagraph
    {
        get => selectedHistoryParagraph;
        set
        {
            if (SetProperty(ref selectedHistoryParagraph, value) && value is not null)
            {
                _ = SelectSavedParagraphAsync(value.ParagraphId);
            }
        }
    }

    public ContentSourceViewModel? SelectedContentSource
    {
        get => selectedContentSource;
        set
        {
            if (SetProperty(ref selectedContentSource, value))
            {
                ImportSourceCommand.RaiseCanExecuteChanged();
                RepairSourceMetadataCommand.RaiseCanExecuteChanged();
                _ = LoadSelectedSourceDiagnosticsAsync(value);
            }
        }
    }

    public ProjectionDisplayOption? SelectedProjectionDisplayOption
    {
        get => selectedProjectionDisplayOption;
        set
        {
            if (SetProperty(ref selectedProjectionDisplayOption, value))
            {
                if (!suppressProjectionDisplayPreferenceSave && value is not null)
                {
                    ProjectionDisplayService.SavePreference(value.PreferenceKey);
                    StatusText = Loc.F("Msg_ProjectionDisplaySet", value.Label);
                }
            }
        }
    }

    public BibleTranslationOption? SelectedBibleTranslation
    {
        get => selectedBibleTranslation;
        set
        {
            if (SetProperty(ref selectedBibleTranslation, value))
            {
                OnPropertyChanged(nameof(CurrentBibleTranslationDisplay));
                OnPropertyChanged(nameof(CurrentBibleVerseCountDisplay));
                OnPropertyChanged(nameof(SelectedBibleVersionShortDisplay));
                QueueBibleSearch();
            }
        }
    }

    public int GetEffectiveBibleTranslationId()
    {
        if (selectedBibleTranslation is not null)
        {
            return selectedBibleTranslation.Id;
        }

        return SelectedContentLanguage.Code switch
        {
            "fr" => 2,
            "sw" => 3,
            _ => 1
        };
    }

    public BibleVerseResultViewModel? SelectedBibleVerse
    {
        get => selectedBibleVerse;
        set
        {
            if (SetProperty(ref selectedBibleVerse, value))
            {
                if (value is not null && selectedParagraph is not null && !isSermonReadingMode)
                {
                    selectedParagraph = null;
                    OnPropertyChanged(nameof(SelectedParagraph));
                }

                if (value is not null)
                {
                    ClearSelectedSong();
                    IsBibleMode = true;
                }

                OnPropertyChanged(nameof(SelectedParagraphHeader));
                OnPropertyChanged(nameof(SelectedParagraphMeta));
                OnPropertyChanged(nameof(PreviewHeader));
                OnPropertyChanged(nameof(PreviewMeta));
                OnPropertyChanged(nameof(PreviewText));
                OnPropertyChanged(nameof(PreviewMatchRanges));
                OnPropertyChanged(nameof(NextParagraphPreview));
                OnPropertyChanged(nameof(ProjectionParagraphTitle));
                OnPropertyChanged(nameof(ProjectionParagraphNumber));
                OnPropertyChanged(nameof(SelectedParagraphText));
                OnPropertyChanged(nameof(FavoriteButtonText));
                if (value is null)
                {
                    selectedBibleVerseIsFavorite = false;
                    OnPropertyChanged(nameof(FavoriteButtonText));
                }
                else
                {
                    _ = RefreshSelectedBibleFavoriteStateAsync(value.VerseId);
                }

                RaiseCommandStates();
            }
        }
    }

    public SongResultViewModel? SelectedSong
    {
        get => selectedSong;
        set
        {
            if (SetProperty(ref selectedSong, value))
            {
                if (value is not null)
                {
                    ClearNonSongSelection();
                    IsSongsMode = true;
                    _ = LoadSongSectionsAsync(value);
                }
                else
                {
                    SongSections.Clear();
                    SelectedSongSection = null;
                }

                RaiseCurrentSelectionProperties();
                RaiseCommandStates();
            }
        }
    }

    public SongSectionViewModel? SelectedSongSection
    {
        get => selectedSongSection;
        set
        {
            if (SetProperty(ref selectedSongSection, value))
            {
                if (value is not null)
                {
                    ClearNonSongSelection();
                    IsSongsMode = true;
                }

                RaiseCurrentSelectionProperties();
                RaiseCommandStates();
            }
        }
    }

    public BibleNavigationItemViewModel? SelectedBibleNavigationItem
    {
        get => selectedBibleNavigationItem;
        set
        {
            if (SetProperty(ref selectedBibleNavigationItem, value) && value?.Verse is not null)
            {
                SelectedBibleVerse = value.Verse;
                StatusText = Loc.F("Msg_SelectedItem", value.Verse.ReferenceDisplay);
            }
        }
    }

    public string BibleSearchText
    {
        get => bibleSearchText;
        set
        {
            if (!SetProperty(ref bibleSearchText, value))
            {
                return;
            }

            UpdateReferenceBibleScope();
            if (!suppressBibleSearchQueue)
            {
                // Typing in the normal box is the normal search again.
                SetPhraseScope(null, string.Empty);
                QueueBibleSearch();
            }
        }
    }

    public string SongSearchText
    {
        get => songSearchText;
        set
        {
            if (SetProperty(ref songSearchText, value))
            {
                QueueSongSearch();
            }
        }
    }

    public SourceDiagnosticsViewModel SelectedSourceDetails
    {
        get => selectedSourceDetails;
        private set => SetProperty(ref selectedSourceDetails, value);
    }

    public string StatusText
    {
        get => statusText;
        set => SetProperty(ref statusText, value);
    }

    public string? LatestBackupPath
    {
        get => latestBackupPath;
        private set
        {
            if (SetProperty(ref latestBackupPath, value))
            {
                OnPropertyChanged(nameof(LatestBackupDisplay));
                OpenBackupFolderCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string LatestBackupDisplay =>
        string.IsNullOrWhiteSpace(LatestBackupPath)
            ? Loc.T("Msg_NoBackupThisSession")
            : LatestBackupPath;

    public bool IsSearching
    {
        get => isSearching;
        set
        {
            if (SetProperty(ref isSearching, value))
            {
                BibleSearchCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsDatabaseOperationRunning
    {
        get => isDatabaseOperationRunning;
        set
        {
            if (SetProperty(ref isDatabaseOperationRunning, value))
            {
                BackupDatabaseCommand.RaiseCanExecuteChanged();
                RestoreDatabaseCommand.RaiseCanExecuteChanged();
                OpenBackupFolderCommand.RaiseCanExecuteChanged();
                AddNewSourceCommand.RaiseCanExecuteChanged();
                ManageSourcesCommand.RaiseCanExecuteChanged();
                ImportSourceCommand.RaiseCanExecuteChanged();
                RepairSourceMetadataCommand.RaiseCanExecuteChanged();
                ImportBibleCommand.RaiseCanExecuteChanged();
                ClearHistoryCommand.RaiseCanExecuteChanged();
                VerifyProductionDataCommand.RaiseCanExecuteChanged();
                CleanupTestDataCommand.RaiseCanExecuteChanged();
                CleanupBrotherFrankCircularLettersCommand.RaiseCanExecuteChanged();
                TestProjectionDisplayCommand.RaiseCanExecuteChanged();
                RemoveFavoriteCommand.RaiseCanExecuteChanged();
                RemoveBibleFavoriteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool ShowTestSourcesInManageSources
    {
        get => showTestSourcesInManageSources;
        set
        {
            if (SetProperty(ref showTestSourcesInManageSources, value))
            {
                RefreshManageableContentSources();
            }
        }
    }

    public bool IsBibleAvailable
    {
        get => isBibleAvailable;
        private set
        {
            if (SetProperty(ref isBibleAvailable, value))
            {
                OnPropertyChanged(nameof(IsBibleUnavailable));
                BibleSearchCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsBibleUnavailable => !IsBibleAvailable;

    public string CurrentBibleTranslationDisplay =>
        SelectedBibleTranslation is null
            ? Loc.T("Info_NoTranslationImported")
            : Loc.F("Info_CurrentTranslation", SelectedBibleTranslation.Name, SelectedBibleTranslation.Abbreviation);

    public string SelectedBibleVersionShortDisplay =>
        SelectedBibleTranslation is null
            ? Loc.T("Info_VersionNone")
            : SelectedBibleTranslation.Name;

    public bool HasSingleBibleTranslation => BibleTranslations.Count == 1;

    public bool HasMultipleBibleTranslations => BibleTranslations.Count > 1;

    public string CurrentBibleVerseCountDisplay =>
        currentBibleVerseCount <= 0
            ? Loc.T("Info_NoVersesImported")
            : Loc.F("Info_VerseCount", currentBibleVerseCount.ToString("#,0", CultureInfo.InvariantCulture));

    public bool IsProjectionOpen
    {
        get => isProjectionOpen;
        private set
        {
            if (SetProperty(ref isProjectionOpen, value))
            {
                OnPropertyChanged(nameof(ProjectionStatusText));
            }
        }
    }

    public int ResultCount
    {
        get => resultCount;
        set
        {
            if (SetProperty(ref resultCount, value))
            {
                OnPropertyChanged(nameof(LibraryCountText));
                OnPropertyChanged(nameof(CenterPanelTitle));
            }
        }
    }

    public string ProjectionStatusText =>
        IsProjectionOpen
            ? Loc.F("Status_ProjectionOpen", projectionOpenDisplayText)
            : Loc.T("Status_ProjectionClosed");

    public bool HasProjectionPages =>
        IsProjectionOpen &&
        ActiveProjectionContent is not null &&
        projectionPageCount > 1 &&
        CurrentSelectionMatchesActiveProjection();

    public string ProjectionPageIndicatorText =>
        HasProjectionPages ? Loc.F("Msg_PageOf", projectionPageIndex + 1, projectionPageCount) : string.Empty;

    public bool IsBibleMode
    {
        get => isBibleMode;
        private set
        {
            if (SetProperty(ref isBibleMode, value))
            {
                if (value && isSongsMode)
                {
                    isSongsMode = false;
                    OnPropertyChanged(nameof(IsSongsMode));
                }

                OnPropertyChanged(nameof(IsNotBibleMode));
                OnPropertyChanged(nameof(IsNotBibleOrSongsMode));
                OnPropertyChanged(nameof(IsSermonMode));
                OnPropertyChanged(nameof(IsSermonReadingMode));
                OnPropertyChanged(nameof(IsSermonGlobalSearchMode));
                OnPropertyChanged(nameof(CanShowSelectionNavigation));
                OnPropertyChanged(nameof(CenterPanelTitle));
                OnPropertyChanged(nameof(RightPanelTitle));
                OnPropertyChanged(nameof(LibraryCountText));
                OnPropertyChanged(nameof(IsFavoriteButtonVisible));
                OnPropertyChanged(nameof(PreviousButtonText));
                OnPropertyChanged(nameof(NextButtonText));
                OnPropertyChanged(nameof(FavoriteButtonText));
                RaiseCurrentSelectionProperties();
                RaiseCommandStates();
            }
        }
    }

    public bool IsNotBibleMode => !IsBibleMode;

    public bool IsSongsMode
    {
        get => isSongsMode;
        private set
        {
            if (SetProperty(ref isSongsMode, value))
            {
                if (value && isBibleMode)
                {
                    isBibleMode = false;
                    OnPropertyChanged(nameof(IsBibleMode));
                    OnPropertyChanged(nameof(IsNotBibleMode));
                }

                OnPropertyChanged(nameof(IsNotBibleOrSongsMode));
                OnPropertyChanged(nameof(IsSermonMode));
                OnPropertyChanged(nameof(IsSermonReadingMode));
                OnPropertyChanged(nameof(IsSermonGlobalSearchMode));
                OnPropertyChanged(nameof(CanShowSelectionNavigation));
                OnPropertyChanged(nameof(CenterPanelTitle));
                OnPropertyChanged(nameof(LibraryCountText));
                OnPropertyChanged(nameof(IsFavoriteButtonVisible));
                OnPropertyChanged(nameof(PreviousButtonText));
                OnPropertyChanged(nameof(NextButtonText));
                OnPropertyChanged(nameof(FavoriteButtonText));
                RaiseCurrentSelectionProperties();
                RaiseCommandStates();
            }
        }
    }

    public bool IsNotBibleOrSongsMode => !IsBibleMode && !IsSongsMode;

    public bool IsSermonMode => isSermonWorkspaceActive && !IsBibleMode && !IsSongsMode;

    public bool IsSermonReadingMode
    {
        get => isSermonReadingMode && IsSermonMode;
        private set
        {
            if (SetProperty(ref isSermonReadingMode, value))
            {
                OnPropertyChanged(nameof(IsSermonGlobalSearchMode));
                OnPropertyChanged(nameof(SermonReadingHeader));
                OnPropertyChanged(nameof(SermonReadingMeta));
                OnPropertyChanged(nameof(CenterPanelTitle));
                OnPropertyChanged(nameof(SermonHighlightQuery));
                OnPropertyChanged(nameof(PreviewHighlightQuery));
                OnPropertyChanged(nameof(PreviewMatchRanges));

                // Previous/Next Paragraph is bound to CanShowSelectionNavigation, which reads this
                // property. Without this raise the buttons stayed hidden for every document opened
                // without first visiting another library tab, because nothing else told the binding
                // that reading mode had started.
                OnPropertyChanged(nameof(CanShowSelectionNavigation));
                OpenSermonCommand.RaiseCanExecuteChanged();
                BackToSermonSearchResultsCommand.RaiseCanExecuteChanged();
                RaiseCommandStates();
            }
        }
    }

    public bool IsSermonGlobalSearchMode => IsSermonMode && !IsSermonReadingMode;

    public int? FocusedSermonId => focusedSermonId;

    public int FocusedSermonParagraphCount => focusedSermonParagraphs.Count;

    public int FocusedSermonMatchCount => sermonWithinMatches.Count;

    /// <summary>1.0.14: the places to choose from when the PDF prints the typed number more than once.</summary>
    public IReadOnlyList<PrintedNumberChoice> PrintedNumberChoices
    {
        get => printedNumberChoices;
        private set
        {
            if (printedNumberChoices.Count + value.Count > 0 && SetProperty(ref printedNumberChoices, value))
            {
                OnPropertyChanged(nameof(HasPrintedNumberChoices));
            }
        }
    }

    public bool HasPrintedNumberChoices => printedNumberChoices.Count > 0;

    private void ChoosePrintedNumber(PrintedNumberChoice? choice)
    {
        if (choice is null || choice.Paragraph.SermonId != focusedSermonId)
        {
            return;
        }

        sermonWithinMatchIndex = choice.Position - 1;
        SelectedParagraph = choice.Paragraph;
        SermonWithinSearchStatus = Loc.F("SermonFind_GoTo", $"{choice.Paragraph.NumberText} ({choice.Place})");
    }

    public bool CanShowSelectionNavigation => IsBibleMode || IsSongsMode || IsSermonReadingMode;

    public string SermonReadingHeader => focusedSermon is null
        ? Loc.T("Panel_ReadingSermon")
        : Loc.F("Panel_SermonsBreadcrumb", focusedSermon.Title);

    /// <summary>
    /// Author, library and document type of the document being read, so the operator can see at
    /// a glance which library the open document came from.
    /// </summary>
    public string SermonReadingMeta
    {
        get
        {
            if (focusedSermon is null)
            {
                return string.Empty;
            }

            var parts = new[]
            {
                focusedSermon.AuthorDisplayName,
                focusedSermon.SourceDisplayName,
                DescribeContentType(focusedSermon.ContentType)
            };

            return string.Join(" | ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        }
    }

    /// <summary>
    /// "Open Sermon" for preached material, "Open Document" for circular letters and books.
    /// Calling a circular letter a sermon misdescribes what the operator is about to open.
    /// </summary>
    public string OpenDocumentButtonText =>
        SelectedSermon?.OpenButtonText ?? Loc.T("Sermon_Open");

    private static string DescribeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return string.Empty;
        }

        return contentType switch
        {
            "Sermon" or "SermonPdfCollection" => Loc.T("ContentType_Sermon"),
            "CircularLetter" => Loc.T("ContentType_CircularLetter"),
            "Meeting" => Loc.T("ContentType_Meeting"),
            "Book" => Loc.T("ContentType_Book"),
            _ => contentType
        };
    }

    public string CenterPanelTitle =>
        IsBibleMode
            ? Loc.T("Panel_BiblePreview")
            : IsSongsMode
                ? Loc.T("Panel_SongSections")
                : IsSermonReadingMode
                    ? SermonReadingHeader
                    : GetSearchResultsPanelTitle();

    public string RightPanelTitle => Loc.T("Panel_LiveProjection");

    public string LibraryCountText =>
        IsBibleMode
            ? Loc.Count(BibleNavigationItems.Count(item => !item.IsGroupHeader), "Count_BibleResult_One", "Count_BibleResult_Many")
            : IsSongsMode
                ? Loc.Count(SongResults.Count, "Count_Song_One", "Count_Song_Many")
            : isSermonBrowseMode
                ? Loc.Count(ResultCount, "Count_Sermon_One", "Count_Sermon_Many")
            : Loc.Count(ResultCount, "Count_Paragraph_One", "Count_Paragraph_Many");

    /// <summary>
    /// True while an empty-search library browse lists only the first
    /// <see cref="SermonBrowseDisplayLimit"/> documents of a larger library.
    /// </summary>
    public bool IsSermonBrowseCapped =>
        isSermonBrowseMode && !showAllBrowseResults && ResultCount > SermonBrowseDisplayLimit;

    public string SermonBrowseCapNotice =>
        Loc.F(
            "Sermon_BrowseCapNotice",
            SermonResults.Count.ToString("N0"),
            Loc.Count(ResultCount, "Count_Document_One", "Count_Document_Many"));

    public string ShowAllBrowseResultsText =>
        Loc.F("Sermon_ShowAllDocuments", ResultCount.ToString("N0"));

    public string PreviewHeader =>
        IsBibleMode
            ? SelectedBibleVerse?.ReferenceDisplay ?? Loc.T("Bible_ReadyToSearchHeader")
            : IsSongsMode
                ? SelectedSong?.Title ?? Loc.T("Song_ReadyToSearchHeader")
            : SelectedParagraph is null
                ? Loc.T("Sermon_ReadyToSearchHeader")
                : $"{SelectedParagraph.SermonTitle}";

    public string PreviewMeta =>
        IsBibleMode
            ? SelectedBibleVerse?.MetaLine ?? Loc.T("Bible_ReferenceExamples")
            : IsSongsMode
                ? SelectedSongSection is null
                    ? Loc.T("Song_SearchHint")
                    : SelectedSong is { HasMusicalKey: true }
                        ? $"{SelectedSongSection.SectionLabel} | {SelectedSong.MusicalKeyText} | {SelectedSong.FileName}"
                        : $"{SelectedSongSection.SectionLabel} | {SelectedSong?.FileName ?? Loc.T("Song_Source")}"
            : SelectedParagraph is null
                ? Loc.T("Sermon_SearchHintShort")
                : $"{SelectedParagraph.MetadataLine} | {SelectedParagraph.ParagraphLabel}";

    public string PreviewText =>
        IsBibleMode
            ? SelectedBibleVerse?.Text ?? string.Empty
            : IsSongsMode
                ? SelectedSongSection?.Text ?? string.Empty
            : SelectedParagraph?.FullParagraphText ?? string.Empty;

    /// <summary>1.0.13: in an open sermon, the start of the paragraph that comes after the selected one.</summary>
    public string NextParagraphPreview
    {
        get
        {
            if (!IsSermonReadingMode || IsBibleMode || IsSongsMode || SelectedParagraph is not { } current)
            {
                return string.Empty;
            }

            var next = focusedSermonParagraphs
                .Where(paragraph => paragraph.SermonId == current.SermonId && paragraph.ParagraphNumber > current.ParagraphNumber)
                .MinBy(paragraph => paragraph.ParagraphNumber);
            if (next is null)
            {
                return string.Empty;
            }

            var text = next.FullParagraphText.Trim();
            if (text.Length > 160)
            {
                var cut = text.LastIndexOf(' ', 160);
                text = text[..(cut > 80 ? cut : 160)] + " …";
            }

            return Loc.F("Preview_NextParagraph", next.NumberText, text);
        }
    }

    /// <summary>The search of the whole library. In an open sermon only the paragraphs found are marked (<see cref="MarkMatches"/>).</summary>
    public string SermonHighlightQuery =>
        IsSermonReadingMode ? string.Empty : SearchText;

    /// <summary>1.0.14: the words found in the paragraph previewed, in an open sermon.</summary>
    public string PreviewMatchRanges =>
        IsSermonReadingMode ? SelectedParagraph?.MatchRanges ?? string.Empty : string.Empty;

    /// <summary>Highlights the words in these paragraphs, and only there.</summary>
    private void MarkMatches(IReadOnlyList<ParagraphResultViewModel> paragraphs, string query)
    {
        var kept = paragraphs.ToHashSet();
        foreach (var old in markedParagraphs.Where(paragraph => !kept.Contains(paragraph)))
        {
            old.MarkMatch(null);
        }

        foreach (var paragraph in paragraphs)
        {
            paragraph.MarkMatch(query);
        }

        markedParagraphs = [.. paragraphs];
        OnPropertyChanged(nameof(PreviewMatchRanges));
    }

    public string PreviewHighlightQuery =>
        IsSermonMode ? SermonHighlightQuery : string.Empty;

    public string SelectedParagraphHeader =>
        IsBibleMode && SelectedBibleVerse is not null
            ? SelectedBibleVerse.ReferenceDisplay
            : IsSongsMode && SelectedSong is not null
            ? SelectedSong.Title
            : SelectedParagraph is null
            ? Loc.T("Sermon_ReadyToSearchHeader")
            : $"{SelectedParagraph.SermonTitle}";

    public string SelectedParagraphMeta =>
        IsBibleMode && SelectedBibleVerse is not null
            ? SelectedBibleVerse.MetaLine
            : IsSongsMode && SelectedSongSection is not null
            ? $"{SelectedSongSection.SectionLabel} | {SelectedSong?.FileName ?? Loc.T("Song_Source")}"
            : SelectedParagraph is null
            ? Loc.T("Sermon_SearchHintShort")
            : $"{SelectedParagraph.MetadataLine} | {SelectedParagraph.ParagraphLabel}";

    public string ProjectionParagraphTitle =>
        ActiveProjectionContent?.Title ?? "MessageFlow";

    public string ProjectionParagraphNumber =>
        ActiveProjectionContent?.Subtitle ?? string.Empty;

    public string SelectedParagraphText =>
        ActiveProjectionContent?.BodyText ?? string.Empty;

    public ProjectedContentSnapshot? ActiveProjectionContent
    {
        get => activeProjectionContent;
        private set
        {
            // 1.0.14: the size is decided before the slide is shown. A- and A+ pressed since the last
            // slide are for this one only; the one after is automatic again.
            var sameSlide = Equals(activeProjectionContent, value);
            var sizeChanged = false;
            if (value is not null)
            {
                var step = nextProjectionFontScaleStep ?? (sameSlide ? projectionFontScaleStep : 0);
                sizeChanged = step != projectionFontScaleStep;
                projectionFontScaleStep = step;
                nextProjectionFontScaleStep = null;
            }

            if (sameSlide && sizeChanged)
            {
                // Projected again with another size.
                RaiseProjectionTextSizeProperties();
                OnPropertyChanged(nameof(ActiveProjectionContent));
                return;
            }

            if (SetProperty(ref activeProjectionContent, value))
            {
                RaiseProjectionTextSizeProperties();
                OnPropertyChanged(nameof(ProjectionParagraphTitle));
                OnPropertyChanged(nameof(ProjectionParagraphNumber));
                OnPropertyChanged(nameof(SelectedParagraphText));
                OnPropertyChanged(nameof(IsLiveBibleProjection));
                OnPropertyChanged(nameof(IsLiveSongProjection));
                OnPropertyChanged(nameof(IsLiveSermonProjection));
                OnPropertyChanged(nameof(HasProjectionPages));
                OnPropertyChanged(nameof(ProjectionPageIndicatorText));
                RaiseProjectionTextSizeCommandStates();
            }
        }
    }

    public bool IsLiveBibleProjection => ActiveProjectionContent?.ContentType == ProjectionContentType.Bible;

    public bool IsLiveSongProjection => ActiveProjectionContent?.ContentType == ProjectionContentType.Song;

    public bool IsLiveSermonProjection => ActiveProjectionContent?.ContentType == ProjectionContentType.Sermon;

    public int ProjectionFontScaleStep => projectionFontScaleStep;

    /// <summary>Size of the text on the projector as a share of the automatic size.</summary>
    public double ProjectionFontScaleMultiplier => 1.0 + (projectionFontScaleStep * ProjectionFontScaleStepRatio);

    /// <summary>Steps the next slide will have: what A- / A+ asked for, else the automatic size.</summary>
    public int NextProjectionFontScaleStep => nextProjectionFontScaleStep ?? 0;

    public double NextProjectionFontScaleMultiplier => 1.0 + (NextProjectionFontScaleStep * ProjectionFontScaleStepRatio);

    /// <summary>The next slide is shown at the automatic size (it fills the screen).</summary>
    public bool IsProjectionFontAuto => NextProjectionFontScaleStep == 0;

    public string FavoriteButtonText =>
        IsBibleMode
            ? selectedBibleVerseIsFavorite
                ? Loc.T("Bible_RemoveFavorite")
                : Loc.T("Bible_AddFavorite")
            : IsSongsMode
                ? string.Empty
            : SelectedParagraph?.IsFavorite == true
                ? Loc.T("Fav_Remove")
                : Loc.T("Fav_Add");

    public bool IsFavoriteButtonVisible => !IsSongsMode;

    public string PreviousButtonText =>
        IsBibleMode
            ? Loc.T("Bible_PreviousVerse")
            : IsSongsMode
                ? Loc.T("Song_PreviousSection")
                : Loc.T("Sermon_PreviousParagraph");

    public string NextButtonText =>
        IsBibleMode
            ? Loc.T("Bible_NextVerse")
            : IsSongsMode
                ? Loc.T("Song_NextSection")
                : Loc.T("Sermon_NextParagraph");

    public bool IsProjectionHistoryEmpty => ProjectionHistoryItems.Count == 0;

    public bool IsFavoritesEmpty => FavoriteParagraphs.Count == 0 && BibleFavoriteVerses.Count == 0;

    public bool HasFavorites => !IsFavoritesEmpty;

    public bool IsSermonFavoritesEmpty => FavoriteParagraphs.Count == 0;

    public bool IsBibleFavoritesEmpty => BibleFavoriteVerses.Count == 0;

    public bool IsParagraphResultsEmpty => ParagraphResults.Count == 0;

    public bool IsBibleResultsEmpty => BibleNavigationItems.Count == 0;

    public bool IsSongResultsEmpty => SongResults.Count == 0;

    public bool IsSongSectionsEmpty => SongSections.Count == 0;

    public async Task InitializeAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var startupMessages = new List<string>();

        try
        {
            var filterLoadResult = await LoadFilterOptionsAsync(dbContext);
            if (filterLoadResult.LinkedAuthorCount == 0)
            {
                startupMessages.Add(Loc.T("Startup_NoAuthors"));
            }

            if (filterLoadResult.YearCount == 0)
            {
                startupMessages.Add(Loc.T("Startup_NoYears"));
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Author and year filters failed to load.", ex);
            startupMessages.Add(Loc.T("Startup_FiltersFailed"));
        }

        try
        {
            await LoadFavoritesAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Favorites failed to load during startup.", ex);
            startupMessages.Add(Loc.T("Startup_FavoritesFailed"));
        }

        try
        {
            await LoadProjectionHistoryAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection history failed to load during startup.", ex);
            startupMessages.Add(Loc.T("Startup_HistoryFailed"));
        }

        try
        {
            await LoadContentSourcesAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Content sources failed to load during startup.", ex);
            startupMessages.Add(Loc.T("Startup_SourcesFailed"));
        }

        try
        {
            await LoadBibleTranslationsAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible translations failed to load during startup.", ex);
            startupMessages.Add(Loc.T("Startup_BiblesFailed"));
        }

        try
        {
            await RefreshContentAvailabilityAsync();
            App.LogStartupMessage(
                $"Content availability for {ContentLanguageCode}: " +
                $"sermons={HasSermonContentForCurrentLanguage}, songs={HasSongContentForCurrentLanguage}.");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Content language availability failed to load during startup.", ex);
        }

        ShowStartupMessage(startupMessages.Count == 0
            ? StartupStatus()
            : string.Join(' ', startupMessages));

        if (IsBibleAvailable)
        {
            // After the window is interactive, so startup time is unchanged.
            _ = Task.Delay(TimeSpan.FromSeconds(3)).ContinueWith(_ => WarmSmartBibleSearchAsync(), TaskScheduler.Default).Unwrap();
        }

        _ = WarmSermonSearchAsync();
    }

    /// <summary>
    /// Runs two ordinary sermon searches in the background after startup and shows nothing. The
    /// first real search and the first sermon opened used to wait 2 to 3 seconds while Windows read
    /// the search index from the disk and .NET prepared the code.
    /// </summary>
    private async Task WarmSermonSearchAsync()
    {
        try
        {
            var language = ContentLanguageCode;
            var sources = VisibleContentSourceIds;
            var phrase = language switch
            {
                "fr" => "la parole de Dieu est la vérité",
                "sw" => "neno la Mungu ni kweli",
                _ => "the word of God is the truth"
            };
            var started = Stopwatch.StartNew();
            foreach (var query in new[] { "62-0318", phrase })
            {
                var results = await LoadSearchResultsAsync(
                    new SearchSnapshot(query, null, null, null, 0, false, language, sources),
                    CancellationToken.None);
                if (results.FirstOrDefault() is { } first)
                {
                    await LoadSermonParagraphsAsync(first.SermonId);
                }
            }

            App.LogStartupMessage($"Sermon search ready in {started.ElapsedMilliseconds} ms.");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Sermon search could not be prepared; the first search may be slow.", ex);
        }
    }

    public Task RefreshFavoritesAsync()
    {
        return LoadFavoritesAsync();
    }

    public Task RefreshProjectionHistoryAsync()
    {
        return LoadProjectionHistoryAsync();
    }

    /// <summary>
    /// Brings Brother Frank publication metadata up to date during startup, behind the splash.
    /// A repair ends in a full search-index rebuild that holds a write lock for minutes, so it
    /// must finish before the main window accepts input; running it after the window was shown
    /// is what left clicks and language switches failing with "database is locked". It touches
    /// no UI and is meant to run on a background thread. It never fails startup: on error it
    /// logs and the Admin repair remains available.
    /// </summary>
    public static async Task RepairBrotherFrankPublicationMetadataAsync(IServiceScopeFactory scopeFactory)
    {
        if (!ShowBrotherFrankLibrary)
        {
            App.LogStartupMessage("Brother Frank library is hidden until official import; skipping publication metadata refresh.");
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            if (!await HasBrotherFrankPublicationMetadataDriftAsync(dbContext))
            {
                App.LogStartupMessage("Brother Frank publication metadata already current.");
                return;
            }

            App.LogStartupMessage("Brother Frank publication metadata repair running before UI startup.");
            await EnsureBrotherFrankPublicationMetadataAsync(dbContext);
            App.LogStartupMessage("Brother Frank publication metadata repair completed.");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Brother Frank publication metadata repair failed during startup.", ex);
        }
    }

    public async Task RefreshLibrariesAfterImportAsync()
    {
        await RefreshFilterOptionsPreservingSelectionAsync();
        await LoadContentSourcesAsync(SelectedContentSource?.Id);
        QueueSearch();
        QueueSongSearch();
        StatusText = Loc.T("Msg_ImportedLibraryContentSearchableNow");
    }

    private async Task ClearHistoryAsync()
    {
        var confirmation = MessageBox.Show(
            Loc.T("Confirm_ClearHistory"),
            Loc.T("Confirm_ClearHistoryTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes)
        {
            StatusText = Loc.T("Msg_HistoryKept");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            await dbContext.ProjectionHistories.ExecuteDeleteAsync();

            ProjectionHistoryItems.Clear();
            SelectedHistoryParagraph = null;
            StatusText = Loc.T("Msg_HistoryCleared");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Clear history failed.", ex);
            StatusText = Loc.F("Msg_HistoryClearFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_HistoryClearFailed", ex.Message),
                Loc.T("Cap_ClearHistory"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task VerifyProductionDataAsync()
    {
        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_VerifyingProductionData");

            var report = await BuildProductionVerificationReportAsync();
            var window = new MessageFlow.App.ProductionVerificationWindow(report)
            {
                Owner = WindowPlacement.ResolveOwner(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            window.ShowDialog();

            StatusText = report.All(item => item.Passed)
                ? Loc.T("Msg_ProductionPassed")
                : Loc.T("Msg_ProductionToReview");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Production data verification failed.", ex);
            StatusText = Loc.F("Msg_ProductionVerificationFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_ProductionFailed", ex.Message),
                Loc.T("Cap_VerifyProduction"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task<IReadOnlyList<ProductionVerificationItem>> BuildProductionVerificationReportAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var items = new List<ProductionVerificationItem>();

        var branhamSource = await dbContext.ContentSources
            .AsNoTracking()
            .FirstOrDefaultAsync(source => source.Name == "brother_branham" ||
                                           source.DisplayName.Contains("Branham"));
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_BranhamSource"),
            branhamSource is not null,
            Loc.T(branhamSource is null ? "Verify_BranhamSourceMissing" : "Verify_BranhamSourceOk")));

        var branhamDocumentCount = branhamSource is null
            ? 0
            : await dbContext.Sermons
                .AsNoTracking()
                .CountAsync(sermon => sermon.ContentSourceId == branhamSource.Id);
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_BranhamDocuments"),
            branhamDocumentCount is >= 1_150 and <= 1_260,
            Loc.F("Verify_DocumentsFound", branhamDocumentCount.ToString("N0"))));

        var branhamParagraphCount = branhamSource is null
            ? 0
            : await dbContext.SermonParagraphs
                .AsNoTracking()
                .CountAsync(paragraph => paragraph.Sermon!.ContentSourceId == branhamSource.Id);
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_BranhamParagraphs"),
            branhamParagraphCount > 190_000,
            Loc.F("Verify_ParagraphsFound", branhamParagraphCount.ToString("N0"))));

        var kjvTranslation = await dbContext.BibleTranslations
            .AsNoTracking()
            .FirstOrDefaultAsync(translation => translation.Abbreviation == "KJV");
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_Kjv"),
            kjvTranslation is not null,
            Loc.T(kjvTranslation is null ? "Verify_KjvMissing" : "Verify_KjvOk")));

        var bibleBookCount = await dbContext.BibleBooks
            .AsNoTracking()
            .CountAsync();
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_BibleBooks"),
            bibleBookCount == 66,
            Loc.F("Verify_BooksFound", bibleBookCount.ToString("N0"))));

        var kjvVerseCount = kjvTranslation is null
            ? 0
            : await dbContext.BibleVerses
                .AsNoTracking()
                .CountAsync(verse => verse.TranslationId == kjvTranslation.Id);
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_KjvVerses"),
            kjvVerseCount == 31_102,
            Loc.F("Verify_VersesFound", kjvVerseCount.ToString("N0"))));

        if (kjvTranslation is not null)
        {
            items.Add(await VerifyBibleVerseAsync(dbContext, kjvTranslation.Id, "Genesis", 1, 1));
            items.Add(await VerifyBibleVerseAsync(dbContext, kjvTranslation.Id, "John", 3, 16));
            items.Add(await VerifyBibleVerseAsync(dbContext, kjvTranslation.Id, "Revelation", 22, 21));
        }
        else
        {
            foreach (var reference in new[] { "Genesis 1:1", "John 3:16", "Revelation 22:21" })
            {
                items.Add(new ProductionVerificationItem(reference, false, Loc.T("Verify_NoKjvForVerse")));
            }
        }

        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_SourceList"),
            ManageableContentSources.All(source => !LooksLikeTestSource(source) && !IsDeferredFrankLibrary(source)),
            Loc.T("Verify_SourceListOk")));

        var searchIndexExists = await SearchIndexExistsAsync();
        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_SearchIndex"),
            searchIndexExists,
            Loc.T(searchIndexExists ? "Verify_SearchIndexOk" : "Verify_SearchIndexMissing")));

        items.Add(new ProductionVerificationItem(
            Loc.T("Verify_ProjectionWindow"),
            true,
            Loc.T("Verify_ProjectionWindowOk")));

        return items;
    }

    private static async Task<ProductionVerificationItem> VerifyBibleVerseAsync(
        MessageFlowDbContext dbContext,
        int translationId,
        string bookName,
        int chapter,
        int verse)
    {
        var exists = await dbContext.BibleVerses
            .AsNoTracking()
            .AnyAsync(row =>
                row.TranslationId == translationId &&
                row.BibleBook!.Name == bookName &&
                row.Chapter == chapter &&
                row.Verse == verse);

        var reference = $"{bookName} {chapter}:{verse}";
        return new ProductionVerificationItem(
            reference,
            exists,
            Loc.F(exists ? "Verify_VerseOk" : "Verify_VerseMissing", reference));
    }

    private static async Task<bool> SearchIndexExistsAsync()
    {
        var connectionString = MessageFlowDatabase.CreateConnectionString(MessageFlowDatabase.DefaultDatabasePath);

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(1)
            FROM sqlite_master
            WHERE type = 'table'
              AND name = 'SermonParagraphsFts';
            """;

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result) > 0;
    }

    private async Task RebuildSermonSearchIndexAsync()
    {
        SermonCatalog.Invalidate();
        var confirmation = MessageBox.Show(
            Loc.T("Confirm_RebuildIndex"),
            Loc.T("Confirm_RebuildIndexTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes)
        {
            StatusText = Loc.T("Msg_SermonSearchIndexRebuildCanceled");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_RebuildingSermonSearchIndex");
            await MessageFlowDatabaseRepair.RebuildSearchIndexAsync(MessageFlowDatabase.DefaultDatabasePath, App.LogStartupMessage);
            StatusText = Loc.T("Msg_SermonSearchIndexRebuilt");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Sermon search index rebuild failed.", ex);
            StatusText = Loc.F("Msg_SermonSearchIndexRebuildFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_IndexRebuildFailed", ex.Message),
                Loc.T("Cap_RebuildIndex"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task CleanupTestDataAsync()
    {
        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_CheckingTestData");

            var preview = await BuildTestDataCleanupPreviewAsync();
            if (preview.SourceCount == 0)
            {
                StatusText = Loc.T("Msg_NoTestData");
                MessageBox.Show(
                    Loc.T("Box_NoTestSources"),
                    Loc.T("Cap_CleanupTestData"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var confirmationWindow = new MessageFlow.App.TestDataCleanupWindow(preview)
            {
                Owner = WindowPlacement.ResolveOwner(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            if (confirmationWindow.ShowDialog() != true)
            {
                StatusText = Loc.T("Msg_TestDataCleanupCanceled");
                return;
            }

            var databasePath = MessageFlowDatabase.DefaultDatabasePath;
            var backupPath = Path.Combine(
                Path.GetDirectoryName(databasePath) ?? Directory.GetCurrentDirectory(),
                "backups",
                $"messageflow_before_test_cleanup_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            BackupDatabaseFile(databasePath, backupPath);
            LatestBackupPath = backupPath;

            await DeleteTestDataAsync(preview);
            await LoadContentSourcesAsync();
            await RefreshFilterOptionsPreservingSelectionAsync();

            StatusText = Loc.T("Msg_TestDataCleanupCompleted");
            MessageBox.Show(
                Loc.F("Box_TestCleanupDone", backupPath),
                Loc.T("Cap_CleanupTestData"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Test data cleanup failed.", ex);
            StatusText = Loc.F("Msg_TestDataCleanupFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_TestCleanupFailed", ex.Message),
                Loc.T("Cap_CleanupTestData"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task<TestDataCleanupPreview> BuildTestDataCleanupPreviewAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var sourceRows = await dbContext.ContentSources
            .AsNoTracking()
            .ToListAsync();

        var testSources = sourceRows
            .Where(source => !string.Equals(source.Name, "brother_branham", StringComparison.OrdinalIgnoreCase))
            .Where(source => LooksLikeTestSource(source.Name, source.DisplayName, source.LocalFolderPath))
            .OrderBy(source => source.DisplayName)
            .ToList();

        var sourcePreviews = new List<TestDataCleanupSourcePreview>();
        foreach (var source in testSources)
        {
            var documentCount = await dbContext.Sermons
                .AsNoTracking()
                .CountAsync(sermon => sermon.ContentSourceId == source.Id);
            var paragraphCount = await dbContext.SermonParagraphs
                .AsNoTracking()
                .CountAsync(paragraph => paragraph.Sermon!.ContentSourceId == source.Id);
            var favoriteCount = await dbContext.FavoriteParagraphs
                .AsNoTracking()
                .CountAsync(favorite => favorite.SermonParagraph!.Sermon!.ContentSourceId == source.Id);
            var historyCount = await dbContext.ProjectionHistories
                .AsNoTracking()
                .CountAsync(history => history.SermonParagraph!.Sermon!.ContentSourceId == source.Id);

            sourcePreviews.Add(new TestDataCleanupSourcePreview(
                source.Id,
                source.DisplayName,
                ContentSourceTypeOption.GetLabel(source.SourceType),
                string.IsNullOrWhiteSpace(source.LocalFolderPath) ? "No local folder configured." : source.LocalFolderPath,
                documentCount,
                paragraphCount,
                favoriteCount,
                historyCount));
        }

        return new TestDataCleanupPreview(sourcePreviews);
    }

    private async Task DeleteTestDataAsync(TestDataCleanupPreview preview)
    {
        var sourceIds = preview.Sources.Select(source => source.SourceId).ToArray();
        if (sourceIds.Length == 0)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var testParagraphIds = dbContext.SermonParagraphs
            .Where(paragraph => paragraph.Sermon!.ContentSourceId != null &&
                                sourceIds.Contains(paragraph.Sermon.ContentSourceId.Value))
            .Select(paragraph => paragraph.Id);

        await dbContext.FavoriteParagraphs
            .Where(favorite => testParagraphIds.Contains(favorite.SermonParagraphId))
            .ExecuteDeleteAsync();
        await dbContext.ProjectionHistories
            .Where(history => testParagraphIds.Contains(history.SermonParagraphId))
            .ExecuteDeleteAsync();
        await dbContext.SermonParagraphs
            .Where(paragraph => paragraph.Sermon!.ContentSourceId != null &&
                                sourceIds.Contains(paragraph.Sermon.ContentSourceId.Value))
            .ExecuteDeleteAsync();
        await dbContext.Sermons
            .Where(sermon => sermon.ContentSourceId != null &&
                             sourceIds.Contains(sermon.ContentSourceId.Value))
            .ExecuteDeleteAsync();
        await dbContext.ContentSources
            .Where(source => sourceIds.Contains(source.Id))
            .ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }

    private async Task CleanupBrotherFrankCircularLettersAsync()
    {
        BrotherFrankCircularLetterCleanupPreview preview;
        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_CheckingFrankLetters");
            preview = await BuildBrotherFrankCircularLetterCleanupPreviewAsync();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Brother Frank cleanup preview failed.", ex);
            StatusText = Loc.F("Msg_BrotherFrankCleanupPreviewFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_FrankPreviewFailed", ex.Message),
                Loc.T("Cap_CleanupFrank"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }

        if (preview.DocumentCount == 0)
        {
            StatusText = Loc.T("Msg_NoFrankLetters");
            MessageBox.Show(
                Loc.T("Msg_NoFrankLetters"),
                Loc.T("Cap_CleanupFrank"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var sampleText = preview.SampleTitles.Count == 0
            ? Loc.T("Msg_NoSampleTitles")
            : string.Join(Environment.NewLine, preview.SampleTitles.Select(title => $"- {title}"));
        var confirmation = MessageBox.Show(
            Loc.F("Box_FrankCleanupConfirm", preview.DocumentCount, preview.ParagraphCount, preview.FavoriteCount, preview.HistoryCount, sampleText),
            Loc.T("Cap_ConfirmFrankCleanup"),
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);

        if (confirmation != MessageBoxResult.OK)
        {
            StatusText = Loc.T("Msg_BrotherFrankCleanupCanceled");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_RemovingFrankLetters");

            var databasePath = MessageFlowDatabase.DefaultDatabasePath;
            var backupPath = Path.Combine(
                Path.GetDirectoryName(databasePath) ?? Directory.GetCurrentDirectory(),
                "backups",
                $"messageflow_before_brother_frank_cleanup_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            BackupDatabaseFile(databasePath, backupPath);
            LatestBackupPath = backupPath;

            var removed = await DeleteBrotherFrankCircularLettersAsync();
            await MessageFlowDatabaseRepair.RebuildSearchIndexAsync(databasePath, App.LogStartupMessage);
            await RefreshFilterOptionsPreservingSelectionAsync();
            await LoadContentSourcesAsync(SelectedContentSource?.Id);
            await LoadFavoritesAsync();
            await LoadProjectionHistoryAsync();

            if (SelectedParagraph?.IsCircularLetter == true)
            {
                SetResults([]);
            }

            StatusText = Loc.F("Msg_FrankCleanupDone", removed.DocumentCount, removed.ParagraphCount);
            MessageBox.Show(
                Loc.F("Box_FrankCleanupDone", removed.DocumentCount, removed.ParagraphCount, removed.FavoriteCount, removed.HistoryCount, backupPath),
                Loc.T("Cap_CleanupFrank"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Brother Frank cleanup failed.", ex);
            StatusText = Loc.F("Msg_BrotherFrankCleanupFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_FrankCleanupFailed", ex.Message),
                Loc.T("Cap_CleanupFrank"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task<BrotherFrankCircularLetterCleanupPreview> BuildBrotherFrankCircularLetterCleanupPreviewAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var targetSermonIds = await BrotherFrankCircularLetterSermons(dbContext)
            .Select(sermon => sermon.Id)
            .ToListAsync();

        if (targetSermonIds.Count == 0)
        {
            return BrotherFrankCircularLetterCleanupPreview.Empty;
        }

        var paragraphIds = dbContext.SermonParagraphs
            .Where(paragraph => targetSermonIds.Contains(paragraph.SermonId))
            .Select(paragraph => paragraph.Id);

        var documentCount = targetSermonIds.Count;
        var paragraphCount = await dbContext.SermonParagraphs
            .AsNoTracking()
            .CountAsync(paragraph => targetSermonIds.Contains(paragraph.SermonId));
        var favoriteCount = await dbContext.FavoriteParagraphs
            .AsNoTracking()
            .CountAsync(favorite => paragraphIds.Contains(favorite.SermonParagraphId));
        var historyCount = await dbContext.ProjectionHistories
            .AsNoTracking()
            .CountAsync(history => paragraphIds.Contains(history.SermonParagraphId));
        var sampleTitles = await BrotherFrankCircularLetterSermons(dbContext)
            .OrderBy(sermon => sermon.Year)
            .ThenBy(sermon => sermon.Title)
            .Select(sermon => sermon.Title)
            .Take(8)
            .ToListAsync();

        return new BrotherFrankCircularLetterCleanupPreview(
            documentCount,
            paragraphCount,
            favoriteCount,
            historyCount,
            sampleTitles);
    }

    private async Task<BrotherFrankCircularLetterCleanupPreview> DeleteBrotherFrankCircularLettersAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var targetSermonIds = await BrotherFrankCircularLetterSermons(dbContext)
            .Select(sermon => sermon.Id)
            .ToListAsync();

        if (targetSermonIds.Count == 0)
        {
            return BrotherFrankCircularLetterCleanupPreview.Empty;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var targetParagraphIds = dbContext.SermonParagraphs
            .Where(paragraph => targetSermonIds.Contains(paragraph.SermonId))
            .Select(paragraph => paragraph.Id);

        var favoriteCount = await dbContext.FavoriteParagraphs
            .Where(favorite => targetParagraphIds.Contains(favorite.SermonParagraphId))
            .ExecuteDeleteAsync();
        var historyCount = await dbContext.ProjectionHistories
            .Where(history => targetParagraphIds.Contains(history.SermonParagraphId))
            .ExecuteDeleteAsync();
        var paragraphCount = await dbContext.SermonParagraphs
            .Where(paragraph => targetSermonIds.Contains(paragraph.SermonId))
            .ExecuteDeleteAsync();
        var documentCount = await dbContext.Sermons
            .Where(sermon => targetSermonIds.Contains(sermon.Id))
            .ExecuteDeleteAsync();

        dbContext.ImportLogs.Add(new ImportLog
        {
            FilePath = "Brother Frank Circular Letter cleanup",
            Status = "Cleanup",
            Message =
                $"Removed {documentCount} Brother Frank Circular Letter documents, {paragraphCount} paragraphs, " +
                $"{favoriteCount} linked favorites, and {historyCount} linked history items.",
            ImportedAt = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return new BrotherFrankCircularLetterCleanupPreview(
            documentCount,
            paragraphCount,
            favoriteCount,
            historyCount,
            []);
    }

    private static IQueryable<Sermon> BrotherFrankCircularLetterSermons(MessageFlowDbContext dbContext)
    {
        return dbContext.Sermons
            .Where(sermon =>
                sermon.ContentSource != null &&
                sermon.ContentSource.SourceType == "CircularLetter" &&
                (
                    (sermon.Author != null &&
                     (sermon.Author.DisplayName == "Brother Frank" ||
                      sermon.Author.FullName == "Ewald Frank")) ||
                    EF.Functions.Like(sermon.ContentSource.Name, "%ewald%") ||
                    EF.Functions.Like(sermon.ContentSource.DisplayName, "%Ewald Frank%") ||
                    EF.Functions.Like(sermon.ContentSource.DisplayName, "%Brother Frank%")
                ) &&
                (EF.Functions.Like(sermon.Title, "Circular Letter%") ||
                 EF.Functions.Like(sermon.SermonCode, "CL-%")));
    }

    public void SetBibleMode(bool enabled)
    {
        IsBibleMode = enabled;
        if (enabled)
        {
            IsSongsMode = false;
            StatusText = SelectedBibleVerse is null
                ? Loc.T("Msg_BibleSearchByBook")
                : Loc.F("Msg_SelectedItem", SelectedBibleVerse.ReferenceDisplay);
            return;
        }

        if (IsSongsMode)
        {
            return;
        }

        if (SelectedParagraph is null && ParagraphResults.Count > 0)
        {
            SelectedParagraph = ParagraphResults.FirstOrDefault();
        }

        StatusText = SelectedParagraph is null
            ? Loc.T("Sermon_SearchHintShort")
            : Loc.F("Status_SelectedParagraph", SelectedParagraph.NumberText);
    }

    public void SetSermonWorkspaceActive(bool active)
    {
        if (isSermonWorkspaceActive == active)
        {
            return;
        }

        isSermonWorkspaceActive = active;
        if (!active)
        {
            sermonWithinSearchDebounce?.Cancel();
            ClearSermonWithinSearch(resetText: true);
        }

        OnPropertyChanged(nameof(IsSermonMode));
        OnPropertyChanged(nameof(IsSermonReadingMode));
        OnPropertyChanged(nameof(IsSermonGlobalSearchMode));
        OnPropertyChanged(nameof(CanShowSelectionNavigation));
        OnPropertyChanged(nameof(CenterPanelTitle));
        OnPropertyChanged(nameof(RightPanelTitle));
        RaiseCurrentSelectionProperties();
        OpenSermonCommand.RaiseCanExecuteChanged();
        BackToSermonSearchResultsCommand.RaiseCanExecuteChanged();
        RaiseCommandStates();
    }

    public void SetSongsMode(bool enabled)
    {
        IsSongsMode = enabled;
        if (enabled)
        {
            IsBibleMode = false;
            RestoreLibraryStatusText();
            QueueSongSearch();
            return;
        }

        songSearchDebounce?.Cancel();
        Interlocked.Increment(ref songSearchRequestVersion);
        IsSearching = false;

        if (!IsBibleMode && SelectedParagraph is null && ParagraphResults.Count > 0)
        {
            SelectedParagraph = ParagraphResults.FirstOrDefault();
        }

        RestoreLibraryStatusText();
    }

    private void RestoreLibraryStatusText()
    {
        if (IsSongsMode)
        {
            StatusText = SelectedSongSection is null
                ? HasSongContentForCurrentLanguage
                    ? Loc.T("Song_SearchHint")
                    : Loc.F("Song_NoContentForLanguage", SelectedContentLanguage.NativeName)
                : Loc.F("Msg_SelectedItem", SelectedSongSection.SectionLabel);
            return;
        }

        if (IsBibleMode)
        {
            StatusText = SelectedBibleVerse is null
                ? Loc.T("Bible_SearchHint")
                : Loc.F("Msg_SelectedItem", SelectedBibleVerse.ReferenceDisplay);
            return;
        }

        StatusText = SelectedParagraph is null
            ? Loc.T("Sermon_SearchHintShort")
            : Loc.F("Status_SelectedParagraph", SelectedParagraph.NumberText);
    }

    public async Task BackupDatabaseAsync()
    {
        var databasePath = MessageFlowDatabase.DefaultDatabasePath;
        var defaultBackupName = $"messageflow_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("Msg_BackupDialogTitle"),
            AddExtension = true,
            DefaultExt = ".db",
            Filter = Loc.T("Msg_DatabaseFileFilter"),
            FileName = defaultBackupName,
            InitialDirectory = EnsureBackupsFolder(),
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_BackingUpDatabase");

            await Task.Run(() => BackupDatabaseFile(databasePath, dialog.FileName));

            LatestBackupPath = dialog.FileName;
            StatusText = Loc.F("Msg_BackupCompletedSuccessfully", dialog.FileName);

            MessageBox.Show(
                Loc.F("Box_BackupDone", dialog.FileName),
                Loc.T("Cap_Backup"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Database backup failed.", ex);
            StatusText = Loc.F("Msg_BackupFailed", ex.Message);
            // The status bar is behind the administration window: say it where the operator looks.
            MessageBox.Show(StatusText, Loc.T("Cap_Backup"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    public async Task RestoreDatabaseAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Msg_RestoreDialogTitle"),
            InitialDirectory = EnsureBackupsFolder(),
            CheckFileExists = true,
            DefaultExt = ".db",
            Filter = Loc.T("Msg_DatabaseFileFilter")
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            Loc.T("Confirm_RestoreDatabase"),
            Loc.T("Confirm_RestoreDatabaseTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_RestoringDatabase");

            var databasePath = MessageFlowDatabase.DefaultDatabasePath;
            await Task.Run(() => RestoreDatabaseFile(databasePath, dialog.FileName));
            await MessageFlowDatabaseRepair.RepairAsync(databasePath, App.LogStartupMessage);
            await ReloadAfterDatabaseRestoreAsync();

            StatusText = Loc.T("Msg_RestoreCompletedSuccessfully");
            MessageBox.Show(StatusText, Loc.T("Cap_Backup"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Database restore failed.", ex);
            StatusText = Loc.F("Msg_RestoreFailed", ex.Message);
            MessageBox.Show(StatusText, Loc.T("Cap_Backup"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private void OpenLatestBackupFolder()
    {
        try
        {
            // The folder where the last backup went, otherwise the usual one (also after a restart).
            var backupFolder = LatestBackupFolder() ?? ResolveBackupsFolder();
            if (!Directory.Exists(backupFolder))
            {
                StatusText = Loc.T("Msg_BackupFolderMissing");
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = backupFolder,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            App.LogStartupError("Open backup folder failed.", ex);
            StatusText = Loc.F("Msg_OpenBackupFolderFailed", ex.Message);
        }
    }

    private async Task AddNewSourceAsync()
    {
        var dialog = new AddContentSourceWindow
        {
            Owner = WindowPlacement.ResolveOwner()
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var sourceName = CreateSourceName(dialog.DisplayNameValue);
        var description = string.IsNullOrWhiteSpace(dialog.DescriptionValue)
            ? $"Local {ContentSourceTypeOption.GetLabel(dialog.SourceTypeValue)} source."
            : dialog.DescriptionValue;

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.T("Msg_SavingContentSource");

            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

            var duplicateExists = await dbContext.ContentSources
                .AsNoTracking()
                .AnyAsync(source => source.Name == sourceName);

            if (duplicateExists)
            {
                StatusText = Loc.F("Msg_SourceNamedAlreadyExists", dialog.DisplayNameValue);
                MessageBox.Show(
                    Loc.T("Box_SourceNameExists"),
                    Loc.T("Cap_Sources"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var source = new ContentSource
            {
                Name = sourceName,
                DisplayName = TrimTo(dialog.DisplayNameValue, 200),
                SourceType = dialog.SourceTypeValue,
                Description = TrimTo(description, 1000),
                LocalFolderPath = dialog.LocalFolderPathValue is null
                    ? null
                    : TrimTo(dialog.LocalFolderPathValue, 1024),
                CreatedAt = DateTime.UtcNow
            };

            dbContext.ContentSources.Add(source);
            await dbContext.SaveChangesAsync();
            await LoadContentSourcesAsync(source.Id);

            StatusText = Loc.F("Msg_SourceAdded", source.DisplayName);
        }
        catch (DbUpdateException ex)
        {
            App.LogStartupError("Content source save failed.", ex);
            StatusText = Loc.F("Msg_SourceSaveFailed", ex.GetBaseException().Message);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Content source save failed.", ex);
            StatusText = Loc.F("Msg_SourceSaveFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private void ShowManageSources()
    {
        var dialog = new ManageSourcesWindow(this)
        {
            Owner = WindowPlacement.ResolveOwner(),
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        dialog.ShowDialog();
    }

    private async Task ImportBibleAsync()
    {
        var dialog = new ImportBibleWindow
        {
            Owner = WindowPlacement.ResolveOwner(),
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        if (dialog.ShowDialog() != true || dialog.PreviewSummary is null)
        {
            StatusText = Loc.T("Msg_BibleImportCanceledNoChanges");
            return;
        }

        var preview = dialog.PreviewSummary;
        if (preview.VerseCount == 0)
        {
            StatusText = Loc.T("Msg_NoBibleVersesReady");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.F("Msg_PreparingBibleImport", preview.Abbreviation);

            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

            var translation = await dbContext.BibleTranslations
                .FirstOrDefaultAsync(item => item.Abbreviation == preview.Abbreviation);

            if (translation is not null)
            {
                var existingVerseCount = await dbContext.BibleVerses
                    .CountAsync(verse => verse.TranslationId == translation.Id);

                if (existingVerseCount > 0)
                {
                    var confirmation = MessageBox.Show(
                        Loc.F("Confirm_ImportBibleReplace", preview.Abbreviation),
                        Loc.T("ImportBible_Title"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning,
                        MessageBoxResult.No);

                    if (confirmation != MessageBoxResult.Yes)
                    {
                        StatusText = Loc.T("Msg_BibleImportCanceledKept");
                        return;
                    }
                }
            }

            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            if (translation is null)
            {
                translation = new BibleTranslation
                {
                    Name = TrimTo(preview.TranslationName, 200),
                    Abbreviation = TrimTo(preview.Abbreviation, 40),
                    Language = TrimTo(preview.Language, 80),
                    Description = TrimTo(
                        string.IsNullOrWhiteSpace(preview.Description)
                            ? $"{preview.TranslationName} local CSV import."
                            : preview.Description,
                        1000),
                    CreatedAt = DateTime.UtcNow
                };

                dbContext.BibleTranslations.Add(translation);
                await dbContext.SaveChangesAsync();
            }
            else
            {
                translation.Name = TrimTo(preview.TranslationName, 200);
                translation.Language = TrimTo(preview.Language, 80);
                translation.Description = TrimTo(
                    string.IsNullOrWhiteSpace(preview.Description)
                        ? $"{preview.TranslationName} local CSV import."
                        : preview.Description,
                    1000);

                await dbContext.BibleVerses
                    .Where(verse => verse.TranslationId == translation.Id)
                    .ExecuteDeleteAsync();
                await dbContext.SaveChangesAsync();
            }

            var booksByName = await dbContext.BibleBooks
                .AsNoTracking()
                .ToDictionaryAsync(book => book.Name, StringComparer.OrdinalIgnoreCase);

            var distinctRows = preview.Verses
                .GroupBy(row => new { row.BookName, row.Chapter, row.Verse })
                .Select(group => group.Last())
                .ToList();

            var importedAt = DateTime.UtcNow;
            dbContext.BibleVerses.AddRange(distinctRows.Select(row =>
            {
                if (!booksByName.TryGetValue(row.BookName, out var book))
                {
                    throw new InvalidOperationException($"Bible book is missing from database: {row.BookName}.");
                }

                return new BibleVerse
                {
                    TranslationId = translation.Id,
                    BookId = book.Id,
                    Chapter = row.Chapter,
                    Verse = row.Verse,
                    Text = row.Text,
                    SearchText = row.SearchText,
                    CreatedAt = importedAt
                };
            }));

            await dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            await LoadBibleTranslationsAsync(translation.Id);
            StatusText = Loc.F("Msg_ImportedVerses", preview.Abbreviation, distinctRows.Count);
            MessageBox.Show(
                Loc.F("Box_BibleImported", distinctRows.Count, preview.TranslationName, preview.Abbreviation),
                Loc.T("Cap_ImportBible"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible import failed.", ex);
            StatusText = Loc.F("Msg_BibleImportFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_BibleImportFailed", ex.Message),
                Loc.T("Cap_ImportBible"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task ImportSelectedSourceAsync()
    {
        var source = SelectedContentSource;
        if (source is null)
        {
            StatusText = Loc.T("Msg_SelectSourceImporting");
            return;
        }

        if (!CanImportPdfSourceType(source.SourceType))
        {
            StatusText = Loc.T("Msg_ImportSourceTypeComingSoon");
            MessageBox.Show(
                Loc.T("Msg_ImportSourceTypeComingSoon"),
                Loc.T("Cap_Sources"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(source.LocalFolderPath) || !Directory.Exists(source.LocalFolderPath))
        {
            StatusText = Loc.T("Msg_SourceFolderMissing");
            App.LogStartupMessage(
                $"Import preview failed before scan. Source: {source.DisplayName}. Folder: {source.LocalFolderPath ?? "(none)"}. Reason: folder does not exist.");
            MessageBox.Show(
                Loc.T("Msg_SourceFolderMissing"),
                Loc.T("Cap_Sources"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        ImportPreviewSummary preview;
        var previewStopwatch = Stopwatch.StartNew();
        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.F("Msg_ScanningImportPreview", source.DisplayName);
            App.LogStartupMessage(
                $"Import preview scan starting. Source: {source.DisplayName}. Folder: {source.LocalFolderPath}.");
            preview = await BuildImportPreviewAsync(source);
            previewStopwatch.Stop();
            LogImportPreviewDiagnostics(source, preview, previewStopwatch.ElapsedMilliseconds);
            StatusText = CreateImportPreviewReadyStatus(preview);
        }
        catch (Exception ex)
        {
            previewStopwatch.Stop();
            App.LogStartupError("Source import preview failed.", ex);
            StatusText = Loc.F("Msg_ImportPreviewFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_ImportPreviewFailed", ex.Message),
                Loc.T("Cap_ImportPreview"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }

        bool? previewResult;
        try
        {
            var previewWindow = new ImportPreviewWindow(preview)
            {
                Owner = WindowPlacement.ResolveOwner(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            previewResult = previewWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Source import preview dialog failed to open.", ex);
            StatusText = Loc.F("Msg_ImportPreviewFailed", ex.Message);
            MessageBox.Show(
                Loc.F("Box_ImportPreviewOpenFailed", ex.Message),
                Loc.T("Cap_ImportPreview"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (previewResult != true)
        {
            StatusText = Loc.T("Msg_ImportCanceledNoChanges");
            return;
        }

        if (!preview.CanStartImport)
        {
            StatusText = Loc.T("Msg_NoNewPdfFiles");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.F("Msg_StartingImport", source.DisplayName);

            var progress = new Progress<ImportProgress>(UpdateImportProgress);
            var summary = await Task.Run(async () =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
                var importer = new PdfSermonImporter(dbContext);
                return await importer.ImportAsync(
                    new ImportOptions(
                        source.LocalFolderPath,
                        Force: false,
                        Reset: false,
                        ContentSourceId: source.Id,
                        Progress: progress));
            });

            await RefreshFilterOptionsPreservingSelectionAsync();
            await LoadContentSourcesAsync(source.Id);
            await MessageFlowDatabaseRepair.RebuildSearchIndexAsync(MessageFlowDatabase.DefaultDatabasePath, App.LogStartupMessage);

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                await SearchNowAsync();
            }

            StatusText = Loc.F("Msg_ImportComplete", source.DisplayName, summary.ImportedFiles, summary.ImportedParagraphs, summary.SkippedFiles, summary.ErrorCount);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Source import failed.", ex);
            StatusText = Loc.F("Msg_SourceImportFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private static string CreateImportPreviewReadyStatus(ImportPreviewSummary preview)
    {
        if (preview.PdfFilesFound == 0)
        {
            return Loc.T("Msg_NoPdfInFolder");
        }

        return preview.ReadyToImportFiles == 0
            ? Loc.T("Msg_NoNewFilesReady")
            : Loc.T("Msg_ImportPreviewReady");
    }

    private static void LogImportPreviewDiagnostics(
        ContentSourceViewModel source,
        ImportPreviewSummary preview,
        long elapsedMilliseconds)
    {
        App.LogStartupMessage(
            "Import preview ready." +
            $"{Environment.NewLine}Source: {source.DisplayName}" +
            $"{Environment.NewLine}Folder: {preview.LocalFolderPath}" +
            $"{Environment.NewLine}PDFs found: {preview.PdfFilesFound:N0}" +
            $"{Environment.NewLine}Already imported: {preview.AlreadyImportedFiles:N0}" +
            $"{Environment.NewLine}Ready to import: {preview.ReadyToImportFiles:N0}" +
            $"{Environment.NewLine}Invalid or missing: {preview.InvalidOrMissingFilesCount:N0}" +
            $"{Environment.NewLine}Quality extracted paragraphs: {preview.QualitySummary.TotalExtractedParagraphs:N0}" +
            $"{Environment.NewLine}Quality accepted paragraphs: {preview.QualitySummary.AcceptedParagraphs:N0}" +
            $"{Environment.NewLine}Quality rejected paragraphs: {preview.QualitySummary.TotalRejected:N0}" +
            $"{Environment.NewLine}Scan elapsed ms: {elapsedMilliseconds:N0}");
    }

    private async Task RepairSelectedSourceMetadataAsync()
    {
        var source = SelectedContentSource;
        if (source is null)
        {
            StatusText = Loc.T("Msg_SelectSourceRepairingMetadata");
            return;
        }

        var sourceContext = CreateSourceMetadataContext(source);
        if (SermonMetadataParser.IsBrotherBranhamSource(sourceContext))
        {
            StatusText = Loc.T("Msg_BranhamMetadataProtected");
            MessageBox.Show(
                Loc.T("Box_BranhamMetadataProtected"),
                Loc.T("Cap_Sources"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!SermonMetadataParser.IsEwaldFrankSource(sourceContext))
        {
            StatusText = Loc.T("Msg_RepairLimitedToFrank");
            MessageBox.Show(
                Loc.T("Msg_RepairLimitedToFrank"),
                Loc.T("Cap_Sources"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        SourceMetadataRepairPreview repairPreview;
        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.F("Msg_CheckingRepairPreview", source.DisplayName);
            repairPreview = await BuildSourceMetadataRepairPreviewAsync(source, sourceContext);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Source metadata repair preview failed.", ex);
            StatusText = Loc.F("Msg_SourceMetadataRepairPreviewFailed", ex.Message);
            return;
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }

        if (repairPreview.DocumentCount == 0)
        {
            StatusText = Loc.F("Msg_NoDocumentsFor", source.DisplayName);
            MessageBox.Show(
                Loc.T("Box_NoDocumentsForSource"),
                Loc.T("Cap_RepairMetadata"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var confirmation = MessageBox.Show(
            Loc.F(
                "Box_RepairConfirm",
                source.DisplayName,
                repairPreview.DocumentCount,
                repairPreview.DocumentsToRepairCount,
                Loc.T(repairPreview.WouldChangeSourceType ? "Word_Yes" : "Word_No")),
            Loc.T("Cap_RepairMetadata"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes)
        {
            StatusText = Loc.T("Msg_SourceMetadataRepairCanceled");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            StatusText = Loc.F("Msg_RepairingMetadata", source.DisplayName);

            var repairedCount = await Task.Run(async () =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

                var sourceEntity = await dbContext.ContentSources
                    .FirstOrDefaultAsync(contentSource => contentSource.Id == source.Id);

                if (sourceEntity is null)
                {
                    throw new InvalidOperationException("The selected content source could not be found.");
                }

                var sermons = await dbContext.Sermons
                    .Where(sermon => sermon.ContentSourceId == source.Id)
                    .ToListAsync();

                if (sermons.Count == 0)
                {
                    return 0;
                }

                var authorId = await EnsureSourceRepairAuthorAsync(dbContext, sourceContext);
                var sourceRoot = string.IsNullOrWhiteSpace(source.LocalFolderPath)
                    ? null
                    : Path.GetFullPath(source.LocalFolderPath);
                var repaired = 0;
                var hasCircularLetters = false;

                foreach (var sermon in sermons)
                {
                    var metadataRoot = sourceRoot ??
                                       Path.GetDirectoryName(sermon.SourceFilePath) ??
                                       Directory.GetCurrentDirectory();
                    var metadata = SermonMetadataParser.Parse(
                        sermon.SourceFilePath,
                        metadataRoot,
                        sourceContext);
                    var changed = false;
                    hasCircularLetters = hasCircularLetters ||
                                         metadata.Title.StartsWith("Circular Letter", StringComparison.OrdinalIgnoreCase) ||
                                         metadata.SermonCode.StartsWith("CL-", StringComparison.OrdinalIgnoreCase);

                    if (!string.Equals(sermon.Title, metadata.Title, StringComparison.Ordinal))
                    {
                        sermon.Title = metadata.Title;
                        changed = true;
                    }

                    if (!string.Equals(sermon.SermonCode, metadata.SermonCode, StringComparison.Ordinal))
                    {
                        sermon.SermonCode = metadata.SermonCode;
                        changed = true;
                    }

                    if (sermon.Year != metadata.Year)
                    {
                        sermon.Year = metadata.Year;
                        changed = true;
                    }

                    if (sermon.Date != metadata.Date)
                    {
                        sermon.Date = metadata.Date;
                        changed = true;
                    }

                    if (!string.Equals(sermon.Location, metadata.Location, StringComparison.Ordinal))
                    {
                        sermon.Location = metadata.Location;
                        changed = true;
                    }

                    if (!string.Equals(sermon.Language, metadata.Language, StringComparison.Ordinal))
                    {
                        sermon.Language = metadata.Language;
                        changed = true;
                    }

                    if (sermon.AuthorId != authorId)
                    {
                        sermon.AuthorId = authorId;
                        changed = true;
                    }

                    if (changed)
                    {
                        repaired++;
                    }
                }

                var repairedSourceType = hasCircularLetters ? "CircularLetter" : "Book";
                if (!string.Equals(sourceEntity.DisplayName, "Brother Frank Publications", StringComparison.Ordinal))
                {
                    sourceEntity.DisplayName = "Brother Frank Publications";
                }

                if (!string.Equals(sourceEntity.SourceType, repairedSourceType, StringComparison.OrdinalIgnoreCase))
                {
                    sourceEntity.SourceType = repairedSourceType;
                }

                if (dbContext.ChangeTracker.HasChanges())
                {
                    await dbContext.SaveChangesAsync();
                }

                return repaired;
            });

            await RefreshFilterOptionsPreservingSelectionAsync();
            await LoadContentSourcesAsync(source.Id);
            await MessageFlowDatabaseRepair.RebuildSearchIndexAsync(MessageFlowDatabase.DefaultDatabasePath, App.LogStartupMessage);

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                await SearchNowAsync();
            }

            StatusText = repairedCount == 0
                ? Loc.F("Msg_NoMetadataChanges", source.DisplayName)
                : Loc.F("Msg_RepairedMetadata", repairedCount, source.DisplayName);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Source metadata repair failed.", ex);
            StatusText = Loc.F("Msg_SourceMetadataRepairFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task<SourceMetadataRepairPreview> BuildSourceMetadataRepairPreviewAsync(
        ContentSourceViewModel source,
        SourceMetadataContext sourceContext)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var sermons = await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.ContentSourceId == source.Id)
            .Select(sermon => new SourceDocumentDiagnosticsRow(
                sermon.Title,
                sermon.SermonCode,
                sermon.Year,
                sermon.Date,
                sermon.Location,
                sermon.Language,
                sermon.AuthorId,
                sermon.Author == null
                    ? string.Empty
                    : string.IsNullOrWhiteSpace(sermon.Author.DisplayName)
                        ? sermon.Author.FullName
                        : sermon.Author.DisplayName,
                sermon.SourceFilePath))
            .ToListAsync();

        if (sermons.Count == 0)
        {
            return new SourceMetadataRepairPreview(0, 0, false);
        }

        var authorMetadata = SermonMetadataParser.GetAuthorMetadata(sourceContext);
        var existingAuthorId = await dbContext.Authors
            .AsNoTracking()
            .Where(author => author.FullName == authorMetadata.FullName ||
                             author.DisplayName == authorMetadata.DisplayName)
            .Select(author => (int?)author.Id)
            .FirstOrDefaultAsync();

        var sourceRoot = string.IsNullOrWhiteSpace(source.LocalFolderPath)
            ? null
            : Path.GetFullPath(source.LocalFolderPath);
        var repairCount = 0;
        var hasCircularLetters = false;

        foreach (var sermon in sermons)
        {
            var metadataRoot = sourceRoot ??
                               Path.GetDirectoryName(sermon.SourceFilePath) ??
                               Directory.GetCurrentDirectory();
            var metadata = SermonMetadataParser.Parse(
                sermon.SourceFilePath,
                metadataRoot,
                sourceContext);

            hasCircularLetters = hasCircularLetters || IsCircularLetterMetadata(metadata);

            if (WouldRepairSourceMetadata(sermon, metadata, existingAuthorId))
            {
                repairCount++;
            }
        }

        var repairedSourceType = hasCircularLetters ? "CircularLetter" : "Book";
        var wouldChangeSourceType =
            !string.Equals(source.SourceType, repairedSourceType, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(source.DisplayName, "Brother Frank Publications", StringComparison.Ordinal);

        return new SourceMetadataRepairPreview(sermons.Count, repairCount, wouldChangeSourceType);
    }

    private async Task<ImportPreviewSummary> BuildImportPreviewAsync(ContentSourceViewModel source)
    {
        if (string.IsNullOrWhiteSpace(source.LocalFolderPath))
        {
            throw new InvalidOperationException("The selected source does not have a local folder path.");
        }

        var localFolderPath = Path.GetFullPath(source.LocalFolderPath);
        return await Task.Run(async () =>
        {
            var scan = ScanPdfFiles(localFolderPath);

            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var importedPaths = await dbContext.Sermons
                .AsNoTracking()
                .Select(sermon => sermon.SourceFilePath)
                .ToListAsync();

            var importedSet = importedPaths
                .Select(NormalizeFilePathForComparison)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var readyFiles = scan.PdfFilePaths
                .Where(path => !importedSet.Contains(NormalizeFilePathForComparison(path)))
                .ToList();
            var sourceContext = CreateSourceMetadataContext(source);
            var authorName = SermonMetadataParser.GetAuthorMetadata(sourceContext).DisplayName;
            var metadataSamples = scan.PdfFilePaths
                .Take(10)
                .Select(path => CreateImportPreviewMetadataSample(
                    path,
                    localFolderPath,
                    source,
                    sourceContext,
                    authorName,
                    importedSet))
                .ToList();
            var qualitySummary = ShouldPreviewCircularLetterQuality(sourceContext)
                ? BuildImportPreviewQualitySummary(readyFiles)
                : ImportPreviewQualitySummary.Empty;

            return new ImportPreviewSummary(
                source.DisplayName,
                source.SourceTypeDisplay,
                localFolderPath,
                scan.PdfFilePaths.Count,
                scan.PdfFilePaths.Count - readyFiles.Count,
                readyFiles.Count,
                scan.InvalidOrMissingFiles,
                authorName,
                readyFiles,
                metadataSamples,
                qualitySummary);
        });
    }

    private static bool ShouldPreviewCircularLetterQuality(SourceMetadataContext sourceContext)
    {
        return SermonMetadataParser.IsEwaldFrankSource(sourceContext) &&
               string.Equals(sourceContext.SourceType, "CircularLetter", StringComparison.OrdinalIgnoreCase);
    }

    private static ImportPreviewQualitySummary BuildImportPreviewQualitySummary(IReadOnlyList<string> readyFiles)
    {
        if (readyFiles.Count == 0)
        {
            return ImportPreviewQualitySummary.Empty;
        }

        var extractor = new PdfTextExtractor();
        var total = ParagraphQualitySummary.Empty;

        foreach (var filePath in readyFiles)
        {
            try
            {
                var pages = extractor.ExtractPages(filePath);
                var paragraphs = ParagraphSplitter.Split(pages);
                var filtered = CircularLetterParagraphQualityFilter.Apply(paragraphs);
                total = total.Add(filtered.Summary);
            }
            catch (Exception ex)
            {
                App.LogStartupMessage(
                    $"Brother Frank quality preview skipped {Path.GetFileName(filePath)}: {ex.Message}");
            }
        }

        return new ImportPreviewQualitySummary(total);
    }

    private static ImportPreviewMetadataSample CreateImportPreviewMetadataSample(
        string filePath,
        string sourceRoot,
        ContentSourceViewModel source,
        SourceMetadataContext sourceContext,
        string authorName,
        HashSet<string> importedSet)
    {
        var fileName = Path.GetFileName(filePath);
        try
        {
            var metadata = SermonMetadataParser.Parse(filePath, sourceRoot, sourceContext);
            var detectedSourceType = DetectPreviewSourceTypeDisplay(source, metadata);
            var warning = BuildMetadataPreviewWarning(source, metadata, detectedSourceType);
            var status = !string.IsNullOrWhiteSpace(warning)
                ? "Warning"
                : importedSet.Contains(NormalizeFilePathForComparison(filePath))
                    ? "Already Imported"
                    : "Ready";

            return new ImportPreviewMetadataSample(
                fileName,
                metadata.Title,
                metadata.SermonCode,
                metadata.Year,
                authorName,
                detectedSourceType,
                status,
                warning);
        }
        catch (Exception ex)
        {
            return new ImportPreviewMetadataSample(
                fileName,
                "Could not parse metadata",
                "Unknown",
                0,
                authorName,
                source.SourceTypeDisplay,
                "Warning",
                ex.Message);
        }
    }

    private static string DetectPreviewSourceTypeDisplay(
        ContentSourceViewModel source,
        SermonMetadata metadata)
    {
        return IsCircularLetterMetadata(metadata)
            ? ContentSourceTypeOption.GetLabel("CircularLetter")
            : source.SourceTypeDisplay;
    }

    private static string BuildMetadataPreviewWarning(
        ContentSourceViewModel source,
        SermonMetadata metadata,
        string detectedSourceType)
    {
        if (string.IsNullOrWhiteSpace(metadata.Title))
        {
            return "Detected title is empty.";
        }

        if (metadata.Title.Trim().Length < 4)
        {
            return "Detected title is very short.";
        }

        if (metadata.Year <= 0)
        {
            return "Detected year is unknown.";
        }

        if (string.Equals(detectedSourceType, ContentSourceTypeOption.GetLabel("CircularLetter"), StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(source.SourceType, "CircularLetter", StringComparison.OrdinalIgnoreCase))
        {
            return "Detected circular letter metadata. Use Source Type: Circular Letter for production import.";
        }

        return string.Empty;
    }

    private static PdfSourceScanResult ScanPdfFiles(string localFolderPath)
    {
        var pdfFilePaths = new List<string>();
        var invalidOrMissingFiles = new List<string>();

        if (!Directory.Exists(localFolderPath))
        {
            invalidOrMissingFiles.Add($"Missing folder: {localFolderPath}");
            return new PdfSourceScanResult(pdfFilePaths, invalidOrMissingFiles);
        }

        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(localFolderPath);

        while (pendingDirectories.Count > 0)
        {
            var directory = pendingDirectories.Pop();

            try
            {
                foreach (var filePath in Directory.EnumerateFiles(directory, "*.pdf", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        pdfFilePaths.Add(Path.GetFullPath(filePath));
                    }
                    catch (Exception ex)
                    {
                        invalidOrMissingFiles.Add($"{filePath}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                invalidOrMissingFiles.Add($"{directory}: {ex.Message}");
            }

            try
            {
                foreach (var childDirectory in Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        if ((File.GetAttributes(childDirectory) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }

                        pendingDirectories.Push(childDirectory);
                    }
                    catch (Exception ex)
                    {
                        invalidOrMissingFiles.Add($"{childDirectory}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                invalidOrMissingFiles.Add($"{directory}: {ex.Message}");
            }
        }

        pdfFilePaths.Sort(StringComparer.OrdinalIgnoreCase);
        return new PdfSourceScanResult(pdfFilePaths, invalidOrMissingFiles);
    }

    public async Task SearchNowAsync()
    {
        if (isSermonReadingMode)
        {
            StatusText = Loc.T("Msg_UseFindInSermonOrBack");
            return;
        }

        searchDebounce?.Cancel();
        await ExecuteSearchAsync(CreateSearchSnapshot(projectBestResult: false), CancellationToken.None);
    }

    /// <summary>1.0.13: Enter in the find bar of an open sermon projects the paragraph found or typed.</summary>
    public async Task ProjectSermonFindSelectionAsync()
    {
        if (!IsCurrentSermonWithinSearchResultSet())
        {
            await ApplySermonWithinSearchNowAsync();
        }

        if (ProjectCommand.CanExecute(null))
        {
            ProjectCommand.Execute(null);
        }
    }

    public async Task QuickProjectAsync()
    {
        searchDebounce?.Cancel();
        if (await TryQuickProjectBibleReferenceAsync())
        {
            return;
        }

        await ExecuteSearchAsync(CreateSearchSnapshot(projectBestResult: true), CancellationToken.None);
    }

    private async Task SearchBibleAsync()
    {
        bibleSearchDebounce?.Cancel();
        var version = Interlocked.Increment(ref bibleSearchRequestVersion);
        await UpdateBibleNavigationAsync(BibleSearchText.Trim(), selectExactOrKeywordVerse: true, CancellationToken.None, version);
    }

    private void QueueBibleSearch()
    {
        if (!IsBibleMode || !IsBibleAvailable)
        {
            return;
        }

        bibleSearchDebounce?.Cancel();
        bibleSearchDebounce = new CancellationTokenSource();
        var cancellationToken = bibleSearchDebounce.Token;
        var queryText = BibleSearchText.Trim();
        var version = Interlocked.Increment(ref bibleSearchRequestVersion);

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(BibleSearchDebounceMilliseconds, cancellationToken);
                var operation = System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => UpdateBibleNavigationAsync(queryText, selectExactOrKeywordVerse: false, cancellationToken, version));

                await operation.Task.Unwrap();
            }
            catch (OperationCanceledException)
            {
            }
        }, cancellationToken);
    }

    private bool IsCurrentBibleSearch(int version)
    {
        return version == Volatile.Read(ref bibleSearchRequestVersion);
    }

    private async Task UpdateBibleNavigationAsync(
        string queryText,
        bool selectExactOrKeywordVerse,
        CancellationToken cancellationToken,
        int version)
    {
        if (!IsBibleAvailable)
        {
            StatusText = Loc.T("Bible_NotAvailable");
            return;
        }

        var phraseScope = phraseBibleScope;
        var phrase = BiblePhraseText;
        if (phraseScope is null && string.IsNullOrWhiteSpace(queryText))
        {
            ClearBibleNavigation(clearSelectedVerse: true);
            StatusText = Loc.T("Bible_SearchHint");
            return;
        }

        try
        {
            IsSearching = true;
            StatusText = Loc.T("Status_SearchingBible");

            var result = phraseScope is null
                ? await BuildBibleNavigationAsync(queryText, cancellationToken)
                : await BuildBiblePhraseNavigationAsync(phraseScope, phrase, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentBibleSearch(version))
            {
                return;
            }

            IsBibleMode = true;
            ApplyBibleNavigationResult(result, selectExactOrKeywordVerse);
            StatusText = result.Items.Count == 0
                ? Loc.T("Status_NoBibleMatches")
                : result.StatusText;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible search failed.", ex);
            ClearBibleNavigation(clearSelectedVerse: true);
            StatusText = Loc.F("Msg_BibleSearchFailed", ex.Message);
        }
        finally
        {
            if (IsCurrentBibleSearch(version))
            {
                IsSearching = false;
                BibleSearchCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private async Task<BibleNavigationResult> BuildBibleNavigationAsync(
        string queryText,
        CancellationToken cancellationToken)
    {
        if (TryCreateReferenceFromCurrentBook(queryText, out var selectedBookReference))
        {
            return await BuildReferenceNavigationAsync(selectedBookReference, cancellationToken);
        }

        if (BibleReferenceParser.TryParseLoose(queryText, out var reference) && reference.IsValid)
        {
            return await BuildReferenceNavigationAsync(reference, cancellationToken);
        }

        var bookMatches = BibleReferenceParser.FindMatchingBooks(queryText, 16);
        if (bookMatches.Count > 0)
        {
            return new BibleNavigationResult(
                bookMatches
                    .Select(book => BibleNavigationItemViewModel.ForBook(book.Id, book.Name, book.ShortName, book.BookOrder))
                    .ToList(),
                [],
                Loc.F("Status_BooksFound", Loc.Count(bookMatches.Count, "Count_BibleBook_One", "Count_BibleBook_Many")),
                AutoPreviewFirstVerse: false,
                Kind: BibleListKind.Books);
        }

        var looseBooks = FindLooseBookItems(queryText);
        if (looseBooks.Count > 0)
        {
            return new BibleNavigationResult(
                looseBooks,
                [],
                Loc.F("Status_BooksFound", Loc.Count(looseBooks.Count, "Count_BibleBook_One", "Count_BibleBook_Many")),
                AutoPreviewFirstVerse: false,
                Kind: BibleListKind.Books);
        }

        var smartResult = await BuildSmartBibleNavigationAsync(queryText, cancellationToken);
        if (smartResult is not null)
        {
            return smartResult with { Kind = BibleListKind.SearchResults };
        }

        BibleDidYouMean = string.Empty;

        await using var scope = scopeFactory.CreateAsyncScope();
        var bibleSearchService = scope.ServiceProvider.GetRequiredService<IBibleSearchService>();
        var results = await bibleSearchService.SearchAsync(
            new BibleSearchQuery(queryText, GetEffectiveBibleTranslationId(), 200),
            cancellationToken);
        var verses = results.Select(result => new BibleVerseResultViewModel(result)).ToList();
        return new BibleNavigationResult(
            verses.Select(BibleNavigationItemViewModel.ForVerse).ToList(),
            verses,
            Loc.F("Status_BooksFound", Loc.Count(verses.Count, "Count_BibleResult_One", "Count_BibleResult_Many")),
            AutoPreviewFirstVerse: true);
    }

    private async Task<BibleNavigationResult> BuildReferenceNavigationAsync(
        BibleReference reference,
        CancellationToken cancellationToken)
    {
        var verses = await LoadBibleVersesForReferenceAsync(reference, 200, cancellationToken);
        return new BibleNavigationResult(
            verses.Select(BibleNavigationItemViewModel.ForVerse).ToList(),
            verses,
            verses.Count == 0
                ? Loc.F("Status_VerseNotFound", Localizer.Instance.BookReference(reference.BookName, reference.Chapter, reference.Verse))
                : reference.Verse is null
                    ? Loc.F(
                        "Status_VersesFoundIn",
                        Loc.Count(verses.Count, "Count_Verse_One", "Count_Verse_Many"),
                        Localizer.Instance.BookReference(reference.BookName, reference.Chapter))
                    : Loc.F(
                        "Status_SelectedInChapterContext",
                        Localizer.Instance.BookReference(reference.BookName, reference.Chapter, reference.Verse)),
            AutoPreviewFirstVerse: reference.Verse is null,
            SelectedVerseNumber: reference.Verse,
            Kind: BibleListKind.ChapterVerses);
    }

    private async Task<IReadOnlyList<BibleVerseResultViewModel>> LoadBibleVersesForReferenceAsync(
        BibleReference reference,
        int maxResults,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var bibleSearchService = scope.ServiceProvider.GetRequiredService<IBibleSearchService>();
        var queryText = reference.Verse is null
            ? $"{reference.BookName} {reference.Chapter}"
            : $"{reference.BookName} {reference.Chapter}:{reference.Verse}";
        var results = await bibleSearchService.SearchAsync(
            new BibleSearchQuery(queryText, GetEffectiveBibleTranslationId(), maxResults),
            cancellationToken);
        return results.Select(result => new BibleVerseResultViewModel(result)).ToList();
    }

    private async Task ShowBibleChaptersAsync(BibleNavigationItemViewModel item)
    {
        if (!item.IsBook)
        {
            return;
        }

        suppressBibleSearchQueue = true;
        // Keep the search box in the active UI language (Genèse / Mwanzo), not canonical English.
        BibleSearchText = $"{Localizer.Instance.BookName(item.BookName)} ";
        suppressBibleSearchQueue = false;

        var chapters = await LoadBibleChapterItemsAsync(item.BookName, CancellationToken.None);
        BibleResults.Clear();
        BibleNavigationItems.Clear();
        foreach (var chapter in chapters)
        {
            BibleNavigationItems.Add(chapter);
        }

        SelectedBibleNavigationItem = null;
        SelectedBibleVerse = null;
        SetPhraseScope(null, string.Empty);
        SetBibleListKind(BibleListKind.Chapters);
        StatusText = Loc.F(
            "Status_ChaptersFound",
            Loc.Count(chapters.Count, "Count_Chapter_One", "Count_Chapter_Many"),
            Localizer.Instance.BookName(item.BookName));
    }

    private async Task ShowBibleChapterVersesAsync(BibleNavigationItemViewModel item)
    {
        if (!item.IsChapter || item.Chapter is null)
        {
            return;
        }

        KeepBibleSearchResults();
        SetPhraseScope(null, string.Empty);

        suppressBibleSearchQueue = true;
        // Keep the search box in the active UI language (Genèse 1 / Mwanzo 1), not canonical English.
        BibleSearchText = Localizer.Instance.BookReference(item.BookName, item.Chapter.Value);
        suppressBibleSearchQueue = false;

        var reference = new BibleReference(item.BookName, item.Chapter.Value, null, true, string.Empty);
        var verses = await LoadBibleVersesForReferenceAsync(reference, 200, CancellationToken.None);
        ApplyBibleNavigationResult(
            new BibleNavigationResult(
                verses.Select(BibleNavigationItemViewModel.ForVerse).ToList(),
                verses,
                Loc.F(
                    "Status_VersesFoundIn",
                    Loc.Count(verses.Count, "Count_Verse_One", "Count_Verse_Many"),
                    Localizer.Instance.BookReference(item.BookName, item.Chapter.Value)),
                AutoPreviewFirstVerse: false,
                Kind: BibleListKind.ChapterVerses),
            selectExactOrKeywordVerse: false);
    }

    private async Task<IReadOnlyList<BibleNavigationItemViewModel>> LoadBibleChapterItemsAsync(
        string bookName,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var translationId = GetEffectiveBibleTranslationId();
        var chapterRows = await dbContext.BibleVerses
            .AsNoTracking()
            .Where(verse =>
                verse.BibleBook != null &&
                verse.BibleBook.Name == bookName &&
                verse.TranslationId == translationId)
            .GroupBy(verse => new
            {
                verse.BookId,
                verse.BibleBook!.Name,
                verse.BibleBook.BookOrder,
                verse.Chapter
            })
            .Select(group => new
            {
                group.Key.BookId,
                BookName = group.Key.Name,
                group.Key.BookOrder,
                group.Key.Chapter,
                VerseCount = group.Count()
            })
            .OrderBy(row => row.Chapter)
            .ToListAsync(cancellationToken);

        return chapterRows
            .Select(row => BibleNavigationItemViewModel.ForChapter(
                row.BookId,
                row.BookName,
                row.BookOrder,
                row.Chapter,
                row.VerseCount))
            .ToList();
    }

    /// <summary>The item the list must show after a Bible search: the requested verse, else the top.</summary>
    internal static BibleNavigationItemViewModel? ChooseBibleScrollTarget(
        IReadOnlyList<BibleNavigationItemViewModel> items,
        BibleNavigationItemViewModel? selected)
    {
        if (selected is not null && items.Contains(selected))
        {
            return selected;
        }

        return items.Count > 0 ? items[0] : null;
    }

    /// <summary>Raised after the Bible list was replaced; the view scrolls to the given item once laid out.</summary>
    public event Action<BibleNavigationItemViewModel>? BibleScrollRequested;

    private void ApplyBibleNavigationResult(
        BibleNavigationResult result,
        bool selectExactOrKeywordVerse)
    {
        ApplyBibleNavigationResultCore(result, selectExactOrKeywordVerse);
        var target = ChooseBibleScrollTarget(BibleNavigationItems, SelectedBibleNavigationItem);
        if (target is not null)
        {
            BibleScrollRequested?.Invoke(target);
        }
    }

    private void ApplyBibleNavigationResultCore(
        BibleNavigationResult result,
        bool selectExactOrKeywordVerse)
    {
        // One Reset per list instead of Clear() plus one Add() per item: the old results stay on
        // screen until the new ones are ready, and the UI thread rebuilds each list once.
        BibleResults.ReplaceAll(result.Verses);
        BibleNavigationItems.ReplaceAll(result.Items);
        SetBibleListKind(result.Kind);

        var selectedVerseItem = result.SelectedVerseNumber is null
            ? null
            : BibleNavigationItems.FirstOrDefault(item => item.Verse?.Verse == result.SelectedVerseNumber.Value);
        if (selectedVerseItem is not null)
        {
            SelectedBibleNavigationItem = selectedVerseItem;
            return;
        }

        var firstVerseItem = BibleNavigationItems.FirstOrDefault(item => item.IsVerse);
        if (result.AutoPreviewFirstVerse && (selectExactOrKeywordVerse || result.Items.Count == 1) && firstVerseItem is not null)
        {
            SelectedBibleNavigationItem = firstVerseItem;
            return;
        }

        SelectedBibleNavigationItem = null;
        SelectedBibleVerse = null;
    }

    private void ClearBibleNavigation(bool clearSelectedVerse)
    {
        BibleResults.Clear();
        BibleNavigationItems.Clear();
        SetBibleListKind(BibleListKind.None);
        SelectedBibleNavigationItem = null;
        if (clearSelectedVerse)
        {
            SelectedBibleVerse = null;
        }
    }

    private bool TryCreateReferenceFromCurrentBook(string queryText, out BibleReference reference)
    {
        reference = new BibleReference(string.Empty, 0, null, false, string.Empty);
        var selectedBook = SelectedBibleNavigationItem?.IsBook == true
            ? SelectedBibleNavigationItem.BookName
            : SelectedBibleNavigationItem?.BookName;
        if (string.IsNullOrWhiteSpace(selectedBook) ||
            !int.TryParse(queryText.Trim(), out var chapter) ||
            chapter <= 0)
        {
            return false;
        }

        reference = new BibleReference(selectedBook, chapter, null, true, string.Empty);
        return true;
    }

    public async Task ActivateSelectedBibleNavigationItemAsync()
    {
        if (!IsBibleMode)
        {
            return;
        }

        if (SelectedBibleNavigationItem is null)
        {
            await SearchBibleAsync();
            if (SelectedBibleNavigationItem is null && BibleNavigationItems.Count > 0)
            {
                // Word-search results start with a chapter heading: Enter first selects the best
                // verse (shown in the preview); a second Enter projects it.
                var firstHit = BibleNavigationItems.FirstOrDefault(candidate => candidate.IsSearchHit);
                if (firstHit is not null)
                {
                    SelectedBibleNavigationItem = firstHit;
                    BibleScrollRequested?.Invoke(firstHit);
                    return;
                }

                SelectedBibleNavigationItem = BibleNavigationItems[0];
            }
        }

        var item = SelectedBibleNavigationItem;
        if (item is null)
        {
            return;
        }

        if (item.IsBook)
        {
            await ShowBibleChaptersAsync(item);
            return;
        }

        if (item.IsChapter)
        {
            await ShowBibleChapterVersesAsync(item);
            return;
        }

        // F2: a click on a verse found in the second box only previews it, the list stays.
        if (item.IsSearchHit && !IsBiblePhraseOpen)
        {
            await OpenBibleSearchHitAsync(item);
            return;
        }

        if (item.Verse is not null)
        {
            SelectedBibleVerse = item.Verse;
            StatusText = Loc.F("Msg_SelectedItem", item.Verse.ReferenceDisplay);
        }
    }

    private async Task<bool> TryQuickProjectBibleReferenceAsync()
    {
        var queryText = SearchText.Trim();
        if (!IsBibleAvailable ||
            string.IsNullOrWhiteSpace(queryText) ||
            !BibleReferenceParser.TryParse(queryText, out var reference) ||
            !reference.IsValid ||
            reference.Verse is null)
        {
            return false;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var bibleSearchService = scope.ServiceProvider.GetRequiredService<IBibleSearchService>();
            var results = await bibleSearchService.SearchAsync(
                new BibleSearchQuery(queryText, GetEffectiveBibleTranslationId(), 1));
            var result = results.FirstOrDefault();
            if (result is null)
            {
                StatusText = Loc.T("Msg_NoMatchingVerse");
                return true;
            }

            suppressBibleSearchQueue = true;
            BibleSearchText = queryText;
            suppressBibleSearchQueue = false;
            SetPhraseScope(null, string.Empty);
            BibleResults.Clear();
            BibleNavigationItems.Clear();
            SetBibleListKind(BibleListKind.None);
            var verse = new BibleVerseResultViewModel(result);
            BibleResults.Add(verse);
            var navigationItem = BibleNavigationItemViewModel.ForVerse(verse);
            BibleNavigationItems.Add(navigationItem);
            IsBibleMode = true;
            SelectedBibleVerse = verse;
            SelectedBibleNavigationItem = navigationItem;
            await ProjectCurrentBibleSelectionAsync();
            return true;
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible quick project failed.", ex);
            StatusText = Loc.F("Msg_BibleQuickProjectFailed", ex.Message);
            return true;
        }
    }

    private void QueueSongSearch()
    {
        if (!IsSongsMode)
        {
            return;
        }

        songSearchDebounce?.Cancel();
        songSearchDebounce = new CancellationTokenSource();
        var cancellationToken = songSearchDebounce.Token;
        var queryText = SongSearchText.Trim();
        var version = Interlocked.Increment(ref songSearchRequestVersion);

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SearchDebounceMilliseconds, cancellationToken);
                var operation = System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => UpdateSongResultsAsync(queryText, cancellationToken, version));

                await operation.Task.Unwrap();
            }
            catch (OperationCanceledException)
            {
            }
        }, cancellationToken);
    }

    private bool IsCurrentSongSearch(int version)
    {
        return version == Volatile.Read(ref songSearchRequestVersion);
    }

    private async Task UpdateSongResultsAsync(
        string queryText,
        CancellationToken cancellationToken,
        int version)
    {
        if (!IsCurrentSongSearch(version) || !IsSongsMode)
        {
            return;
        }

        try
        {
            IsSearching = true;
            StatusText = string.IsNullOrWhiteSpace(queryText)
                ? Loc.T("Status_LoadingSongs")
                : Loc.T("Status_SearchingSongs");

            await using var scope = scopeFactory.CreateAsyncScope();
            var searchService = scope.ServiceProvider.GetRequiredService<ISongSearchService>();
            var language = ContentLanguageCode;
            var results = await searchService.SearchAsync(
                new SongSearchQuery(queryText, 200, language),
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentSongSearch(version) || !IsSongsMode)
            {
                return;
            }

            SongResults.Clear();
            foreach (var result in WithChurchSongs(results.Select(result => new SongResultViewModel(result)), queryText))
            {
                SongResults.Add(result);
            }

            SelectedSong = SongResults.FirstOrDefault(song => song.SongId == songToSelect) ?? SongResults.FirstOrDefault();
            songToSelect = null;
            var message = songListMessage;
            songListMessage = null;
            StatusText = message ?? (SongResults.Count == 0
                ? IsChurchSongsOnly && queryText.Length == 0
                    ? Loc.T("ChurchSong_NoneYet")
                : HasSongContentForCurrentLanguage || IsChurchSongsOnly
                    ? Loc.T("Status_NoSongsFound")
                    : Loc.F("Song_NoContentForLanguage", SelectedContentLanguage.NativeName)
                : Loc.Count(SongResults.Count, "Count_Song_One", "Count_Song_Many") + ".");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsCurrentSongSearch(version))
            {
                SongResults.Clear();
                SongSections.Clear();
                SelectedSong = null;
                if (IsSongsMode)
                {
                    StatusText = Loc.F("Msg_SongSearchFailed", ex.Message);
                }
            }
        }
        finally
        {
            if (IsCurrentSongSearch(version))
            {
                IsSearching = false;
            }
        }
    }

    private async Task<List<SongSectionViewModel>> LoadLibrarySongSectionsAsync(int songId)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        return await dbContext.SongSections
            .AsNoTracking()
            .Where(section => section.SongId == songId)
            .OrderBy(section => section.SectionOrder)
            .Select(section => new SongSectionViewModel(
                section.Id,
                section.SongId,
                section.SectionOrder,
                section.SectionType,
                section.SectionLabel,
                section.Text))
            .ToListAsync();
    }

    private async Task LoadSongSectionsAsync(SongResultViewModel song)
    {
        try
        {
            var sections = song.IsChurchSong
                ? FindChurchSong(song.SongId) is { } churchSong ? SectionsOf(churchSong) : []
                : await LoadLibrarySongSectionsAsync(song.SongId);

            if (SelectedSong?.SongId != song.SongId)
            {
                return;
            }

            SongSections.Clear();
            foreach (var section in sections)
            {
                SongSections.Add(section);
            }

            SelectedSongSection = song.MatchedSectionId is null
                ? SongSections.FirstOrDefault()
                : SongSections.FirstOrDefault(section => section.SectionId == song.MatchedSectionId.Value) ??
                  SongSections.FirstOrDefault();

            if (IsSongsMode)
            {
                StatusText = SelectedSongSection is null
                    ? Loc.F("Msg_NoLyricSections", song.Title)
                    : Loc.F("Msg_SelectedItem", SelectedSongSection.SectionLabel);
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Song section load failed.", ex);
            SongSections.Clear();
            SelectedSongSection = null;
            if (IsSongsMode)
            {
                StatusText = Loc.F("Msg_SongSectionsLoadFailed", ex.Message);
            }
        }
    }

    private void QueueSearch()
    {
        if (isSermonReadingMode || IsSongsMode || IsBibleMode)
        {
            return;
        }

        searchDebounce?.Cancel();
        searchDebounce = new CancellationTokenSource();
        var cancellationToken = searchDebounce.Token;
        var snapshot = CreateSearchSnapshot(projectBestResult: false);

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SearchDebounceMilliseconds, cancellationToken);
                var operation = System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => ExecuteSearchAsync(snapshot, cancellationToken));

                await operation.Task.Unwrap();
            }
            catch (OperationCanceledException)
            {
            }
        }, cancellationToken);
    }

    private void ExitSermonReadingModeForGlobalSearch()
    {
        if (!isSermonReadingMode)
        {
            return;
        }

        sermonWithinSearchDebounce?.Cancel();
        Interlocked.Increment(ref sermonWithinSearchRequestVersion);
        sermonWithinMatches = [];
        PrintedNumberChoices = [];
        sermonWithinSearchAppliedText = string.Empty;
        sermonWithinSearchAppliedSermonId = null;
        sermonWithinMatchIndex = -1;
        if (!string.IsNullOrEmpty(sermonWithinSearchText))
        {
            sermonWithinSearchText = string.Empty;
            OnPropertyChanged(nameof(SermonWithinSearchText));
        }

        sermonWithinSearchStatus = Loc.T("Sermon_FindInSelected");
        OnPropertyChanged(nameof(SermonWithinSearchStatus));
        OnPropertyChanged(nameof(FocusedSermonMatchCount));

        isSermonReadingMode = false;
        focusedSermonId = null;
        focusedSermon = null;
        focusedSermonParagraphs = [];
        selectedParagraph = null;
        selectedSermon = null;
        ParagraphResults.Clear();
        SermonResults.Clear();
        allParagraphResults = [];
        ResultCount = 0;
        OnPropertyChanged(nameof(SelectedParagraph));
        OnPropertyChanged(nameof(SelectedSermon));
        OnPropertyChanged(nameof(IsSermonReadingMode));
        OnPropertyChanged(nameof(IsSermonGlobalSearchMode));
        OnPropertyChanged(nameof(FocusedSermonId));
        OnPropertyChanged(nameof(FocusedSermonParagraphCount));
        OnPropertyChanged(nameof(SermonReadingHeader));
        OnPropertyChanged(nameof(SermonReadingMeta));
        OnPropertyChanged(nameof(CenterPanelTitle));
        OnPropertyChanged(nameof(SermonHighlightQuery));
        OnPropertyChanged(nameof(PreviewHighlightQuery));
        RaiseSermonWithinSearchCommandStates();
        BackToSermonSearchResultsCommand.RaiseCanExecuteChanged();
        OpenSermonCommand.RaiseCanExecuteChanged();
        RaiseCommandStates();
    }

    private SearchSnapshot CreateSearchSnapshot(bool projectBestResult)
    {
        return new SearchSnapshot(
            SearchText.Trim(),
            SelectedAuthor?.Value,
            SelectedSourceFilter?.Value,
            SelectedYear?.Value,
            Interlocked.Increment(ref searchRequestVersion),
            projectBestResult,
            ContentLanguageCode,
            VisibleContentSourceIds,
            SearchAllLanguages);
    }

    /// <summary>
    /// Content sources the church UI may show, captured from the loaded source filters so the
    /// search query can exclude everything else instead of the results being trimmed afterwards.
    /// Null while the filters have not loaded yet, which means "do not restrict".
    /// </summary>
    private IReadOnlyList<int>? VisibleContentSourceIds
    {
        get
        {
            var ids = SourceFilters
                .Where(option => option.Value is not null)
                .Select(option => option.Value!.Value)
                .ToList();

            return ids.Count == 0 ? null : ids;
        }
    }

    private bool IsCurrentSearch(SearchSnapshot snapshot)
    {
        return snapshot.Version == Volatile.Read(ref searchRequestVersion);
    }

    private async Task ExecuteSearchAsync(
        SearchSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        if (!IsCurrentSearch(snapshot))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(snapshot.QueryText) && !snapshot.HasFilter)
        {
            SetResults([], isSermonBrowseMode: false);
            if (snapshot.ProjectBestResult || DateTime.UtcNow > keepStartupMessageUntil)
            {
                StatusText = snapshot.ProjectBestResult
                    ? Loc.T("Status_NoMatchingParagraph")
                    : Loc.T("Sermon_SearchHintShort");
            }
            IsSearching = false;
            return;
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            IsSearching = true;
            StatusText = Loc.T("Status_Searching");

            var resultViewModels = await LoadSearchResultsAsync(snapshot, cancellationToken);
            var queryMilliseconds = stopwatch.ElapsedMilliseconds;
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentSearch(snapshot))
            {
                return;
            }

            var preferredParagraphId = resultViewModels.FirstOrDefault()?.ParagraphId;

            // Every new browse or search starts capped again; "Show all" lasts for one listing.
            showAllBrowseResults = false;
            SetResults(resultViewModels, preferredParagraphId, snapshot.IsFilterOnlyBrowse);
            var listedMilliseconds = stopwatch.ElapsedMilliseconds;
            var resultCount = resultViewModels.Count;

            // "shown" = after the new results are laid out and drawn: what the operator waits for.
            _ = System.Windows.Application.Current?.Dispatcher.BeginInvoke(
                () => App.LogStartupMessage($"Sermon search: {resultCount} results, query {queryMilliseconds} ms, listed {listedMilliseconds} ms, shown {stopwatch.ElapsedMilliseconds} ms."),
                System.Windows.Threading.DispatcherPriority.ContextIdle);

            if (snapshot.ProjectBestResult)
            {
                if (SelectedParagraph is null)
                {
                    StatusText = Loc.T("Msg_NoMatchingParagraph");
                    return;
                }

                await ProjectCurrentSelectionAsync(recordHistory: !IsProjectionOpen);
                return;
            }

            StatusText = BuildSearchStatus(snapshot, stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsCurrentSearch(snapshot))
            {
                SetResults([], isSermonBrowseMode: false);
                StatusText = Loc.F("Msg_SearchFailed", ex.Message);
            }
        }
        finally
        {
            if (IsCurrentSearch(snapshot))
            {
                IsSearching = false;
            }
        }
    }

    private Task<List<ParagraphResultViewModel>> LoadSearchResultsAsync(
        SearchSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        return Task.Run(async () =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var searchService = scope.ServiceProvider.GetRequiredService<ISermonSearchService>();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var language = snapshot.AllLanguages ? null : snapshot.Language;
            var timing = Stopwatch.StartNew();

            // The sources visible in the church UI are part of the query, not a filter applied to
            // the results afterwards. Removing rows after the query has already applied its LIMIT
            // silently shrinks the page and can empty it entirely.
            var visibleSourceIds = snapshot.VisibleContentSourceIds;

            IReadOnlyList<SearchResult> results = [];
            if (!snapshot.IsFilterOnlyBrowse && !string.IsNullOrWhiteSpace(snapshot.QueryText) && !LooksLikeLookup(snapshot.QueryText))
            {
                // 1.0.13 phase 3: the phrase heard in church, typo tolerant, words in order first.
                // The older search stays for what is not a phrase (codes, "title 12").
                IReadOnlyList<int>? sources = visibleSourceIds;
                if (snapshot.ContentSourceId is { } sourceId)
                {
                    sources = visibleSourceIds is null || visibleSourceIds.Contains(sourceId) ? [sourceId] : [];
                }

                if (sources is not { Count: 0 })
                {
                    var phraseSearch = scope.ServiceProvider.GetRequiredService<SermonPhraseSearch>();
                    var hits = await phraseSearch.SearchAsync(
                        snapshot.QueryText, snapshot.AuthorId, language, sources, snapshot.Year, cancellationToken: cancellationToken);
                    results = SermonPhraseHit.ToSearchResults(hits);
                }
            }

            if (results.Count > 0)
            {
                // The phrase was found: those sermons, best first.
            }
            else if (snapshot.IsFilterOnlyBrowse)
            {
                results = await searchService.BrowseSermonsAsync(
                    snapshot.AuthorId,
                    snapshot.ContentSourceId,
                    snapshot.Year,
                    maxResults: 2000,
                    cancellationToken: cancellationToken,
                    language: language,
                    contentSourceIds: visibleSourceIds);
            }
            else if (snapshot.HasFilter)
            {
                results = await searchService.SearchAsync(
                    new SermonSearchQuery(
                        AuthorId: snapshot.AuthorId,
                        ContentSourceId: snapshot.ContentSourceId,
                        SearchText: string.IsNullOrWhiteSpace(snapshot.QueryText) ? null : snapshot.QueryText,
                        Year: snapshot.Year,
                        MaxResults: 200,
                        Language: language,
                        ContentSourceIds: visibleSourceIds),
                    cancellationToken);
            }
            else
            {
                results = await searchService.SearchAsync(
                    snapshot.QueryText,
                    200,
                    cancellationToken,
                    language,
                    visibleSourceIds);
            }

            var textMilliseconds = timing.ElapsedMilliseconds;
            cancellationToken.ThrowIfCancellationRequested();
            if (!snapshot.IsFilterOnlyBrowse)
            {
                results = MergeTitleHits(await FindSermonsByTitleAsync(dbContext, snapshot, cancellationToken), results);
            }

            var titleMilliseconds = timing.ElapsedMilliseconds - textMilliseconds;
            var viewModels = results
                .Select(result => new ParagraphResultViewModel(result))
                .ToList();
            await ApplyFavoriteStateAsync(dbContext, viewModels, cancellationToken);
            if (timing.ElapsedMilliseconds > 500)
            {
                App.LogStartupMessage($"Sermon search slow: {snapshot.QueryText.Length} characters, text {textMilliseconds} ms, titles {titleMilliseconds} ms, total {timing.ElapsedMilliseconds} ms.");
            }

            return viewModels;
        }, cancellationToken);
    }

    /// <summary>A sermon code ("65-1127", "CL-2005-09") or "title 12" (paragraph 12): the older search answers it.</summary>
    private static bool LooksLikeLookup(string query) =>
        System.Text.RegularExpressions.Regex.IsMatch(query.Trim(), @"^\S.*\s§?\d{1,3}$|^\d{2}-\d{3,4}|^CL-\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private void SetResults(
        List<ParagraphResultViewModel> results,
        int? preferredParagraphId = null,
        bool isSermonBrowseMode = false)
    {
        if (isSermonReadingMode)
        {
            return;
        }

        var timing = Stopwatch.StartNew();
        IsSermonReadingMode = false;
        var browseModeChanged = this.isSermonBrowseMode != isSermonBrowseMode;
        this.isSermonBrowseMode = isSermonBrowseMode;
        allParagraphResults = results;
        ResultCount = allParagraphResults.Count;
        if (browseModeChanged)
        {
            OnPropertyChanged(nameof(LibraryCountText));
        }

        var preferredParagraph = preferredParagraphId is null
            ? allParagraphResults.FirstOrDefault()
            : allParagraphResults.FirstOrDefault(paragraph => paragraph.ParagraphId == preferredParagraphId.Value);

        var sermons = allParagraphResults
            .Select((result, index) => new { Result = result, Index = index })
            .GroupBy(item => item.Result.SermonId)
            .Select(group => new
            {
                Rank = group.Min(item => item.Index),
                 Sermon = new SermonResultViewModel(
                     group.Key,
                     group.First().Result.SermonTitle,
                     group.First().Result.SermonCode,
                     group.First().Result.Year,
                     group.Count(),
                     group.First().Result.AuthorDisplayName,
                     group.First().Result.SourceDisplayName,
                     group.First().Result.SourceType,
                     group.First().Result.ParagraphTextPreview,
                     group.First().Result.ContentType)
             })
            .OrderBy(item => item.Rank)
            .Select(item => item.Sermon)
            .ToList();

        // Only the displayed list is capped. allParagraphResults and ResultCount keep the whole
        // library, so the count shown stays honest and "Show all" needs no second query.
        if (isSermonBrowseMode && !showAllBrowseResults && sermons.Count > SermonBrowseDisplayLimit)
        {
            sermons = sermons.Take(SermonBrowseDisplayLimit).ToList();
        }

        // The Reset from ReplaceAll makes the ListBox drop the old selection, which writes
        // SelectedSermon = null back through the two-way binding. Refreshing paragraphs for a null
        // selection would load every paragraph of the whole library one at a time, only to be
        // replaced moments later when the real next selection is applied below.
        var groupedMs = timing.ElapsedMilliseconds;
        suppressSermonSelectionRefresh = true;
        try
        {
            SermonResults.ReplaceAll(sermons);
        }
        finally
        {
            suppressSermonSelectionRefresh = false;
        }

        var listedMs = timing.ElapsedMilliseconds;

        OnPropertyChanged(nameof(IsSermonBrowseCapped));
        OnPropertyChanged(nameof(SermonBrowseCapNotice));
        OnPropertyChanged(nameof(ShowAllBrowseResultsText));

        var nextSermon = preferredParagraph is null
            ? SermonResults.FirstOrDefault()
            : SermonResults.FirstOrDefault(sermon => sermon.SermonId == preferredParagraph.SermonId);

        if (SelectedSermon == nextSermon)
        {
            RefreshParagraphResultsForSelectedSermon(preferredParagraphId);
        }
        else
        {
            SelectedSermon = nextSermon;
            if (preferredParagraphId is not null)
            {
                RefreshParagraphResultsForSelectedSermon(preferredParagraphId);
            }
        }

        if (timing.ElapsedMilliseconds > 300)
        {
            App.LogStartupMessage($"Result list slow: {sermons.Count} documents, {ParagraphResults.Count} paragraphs; grouped {groupedMs} ms, list {listedMs - groupedMs} ms, selection {timing.ElapsedMilliseconds - listedMs} ms.");
        }
    }

    /// <summary>
    /// Lists every document of the current library browse. The rows are already in memory, so
    /// this re-applies them without the display cap rather than querying again.
    /// </summary>
    private void ShowAllBrowseResults()
    {
        if (!IsSermonBrowseCapped)
        {
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        showAllBrowseResults = true;
        SetResults(allParagraphResults, SelectedParagraph?.ParagraphId, isSermonBrowseMode: true);
        StatusText = Loc.F(
            "Status_BrowseFound",
            Loc.Count(ResultCount, "Count_Document_One", "Count_Document_Many"),
            stopwatch.ElapsedMilliseconds.ToString("N0"));
    }

    private string BuildSearchStatus(SearchSnapshot snapshot, long elapsedMilliseconds)
    {
        if (snapshot.IsFilterOnlyBrowse && IsSermonBrowseCapped)
        {
            return Loc.F(
                "Status_BrowseShowingFirst",
                SermonResults.Count.ToString("N0"),
                Loc.Count(ResultCount, "Count_Document_One", "Count_Document_Many"),
                elapsedMilliseconds.ToString("N0"));
        }

        if (snapshot.IsFilterOnlyBrowse)
        {
            return Loc.F(
                "Status_BrowseFound",
                Loc.Count(ResultCount, "Count_Document_One", "Count_Document_Many"),
                elapsedMilliseconds.ToString("N0"));
        }

        var documentCount = SermonResults.Count;
        if (documentCount == 0)
        {
            if (!HasSermonContentForCurrentLanguage)
            {
                return Loc.F("Sermon_NoContentForLanguage", SelectedContentLanguage.NativeName);
            }

            // Naming the library makes it obvious the search was scoped, rather than leaving the
            // operator wondering whether the phrase is missing everywhere. Results are never
            // widened to another library as a fallback.
            if (snapshot.ContentSourceId is not null)
            {
                var libraryName = SourceFilters
                    .FirstOrDefault(option => option.Value == snapshot.ContentSourceId)
                    ?.Label;

                if (!string.IsNullOrWhiteSpace(libraryName))
                {
                    return Loc.F("Status_NoResultsInLibrary", libraryName);
                }
            }

            var noMatchKind = SermonTextSearchPattern.Create(snapshot.QueryText).IsExactPhrase
                ? Loc.T("Status_NoExactPhrase")
                : Loc.T("Count_NoResults");
            return Loc.F("Status_SearchNoMatch", noMatchKind, elapsedMilliseconds.ToString("N0"));
        }

        var pattern = SermonTextSearchPattern.Create(snapshot.QueryText);
        var matchKind = pattern.IsExactPhrase
            ? Loc.T("Status_ExactPhrase")
            : pattern.Terms.Count > 1
                ? Loc.T("Status_AllWords")
                : Loc.T("Status_Match");

        return Loc.F(
            "Status_SearchFound",
            matchKind,
            Loc.Count(documentCount, "Count_Document_One", "Count_Document_Many"),
            Loc.Count(ResultCount, "Count_Paragraph_One", "Count_Paragraph_Many"),
            elapsedMilliseconds.ToString("N0"));
    }

    private void RefreshParagraphResultsForSelectedSermon(int? preferredParagraphId = null)
    {
        var paragraphs = SelectedSermon is null
            ? allParagraphResults
            : allParagraphResults.Where(paragraph => paragraph.SermonId == SelectedSermon.SermonId);

        // One Reset for the whole list: adding the paragraphs one by one made the list run its
        // selection bookkeeping for each of them (1.2 to 1.7 s for 75 to 189 paragraphs).
        var shown = paragraphs.OrderBy(paragraph => paragraph.ParagraphNumber).ToList();
        if (!isSermonReadingMode)
        {
            MarkMatches(shown, SearchText);
        }

        ParagraphResults.ReplaceAll(shown);

        SelectedParagraph = preferredParagraphId is null
            ? ParagraphResults.FirstOrDefault()
            : ParagraphResults.FirstOrDefault(paragraph => paragraph.ParagraphId == preferredParagraphId.Value) ??
              ParagraphResults.FirstOrDefault();

        if (isSermonReadingMode)
        {
            QueueSermonWithinSearch();
        }
    }


    private void QueueSermonWithinSearch()
    {
        sermonWithinSearchDebounce?.Cancel();
        var queryText = SermonWithinSearchText;
        var version = Interlocked.Increment(ref sermonWithinSearchRequestVersion);
        InvalidateSermonWithinSearchResults(queryText);

        if (string.IsNullOrWhiteSpace(queryText) || focusedSermonId is null || !isSermonReadingMode)
        {
            MarkMatches([], string.Empty);
            return;
        }

        sermonWithinSearchDebounce = new CancellationTokenSource();
        var cancellationToken = sermonWithinSearchDebounce.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SermonWithinSearchDebounceMilliseconds, cancellationToken);
                var operation = System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => ApplySermonWithinSearchAsync(queryText, version, cancellationToken));

                await operation.Task.Unwrap();
            }
            catch (OperationCanceledException)
            {
            }
        }, cancellationToken);
    }

    private async Task ApplySermonWithinSearchAsync(
        string queryText,
        int version,
        CancellationToken cancellationToken = default)
    {
        if (version != Volatile.Read(ref sermonWithinSearchRequestVersion))
        {
            return;
        }

        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();

        sermonWithinMatches = [];
        PrintedNumberChoices = [];
        sermonWithinMatchIndex = -1;
        OnPropertyChanged(nameof(FocusedSermonMatchCount));

        var focusedId = focusedSermonId;
        var readingSermon = focusedSermon;
        if (focusedId is null || readingSermon is null || !isSermonReadingMode)
        {
            SermonWithinSearchStatus = Loc.T("Msg_OpenSermonToFind");
            RaiseSermonWithinSearchCommandStates();
            return;
        }

        if (string.IsNullOrWhiteSpace(queryText))
        {
            SermonWithinSearchStatus = Loc.T("Msg_FindInSermon");
            RaiseSermonWithinSearchCommandStates();
            return;
        }

        if (version != Volatile.Read(ref sermonWithinSearchRequestVersion) ||
            focusedSermonId != focusedId ||
            !isSermonReadingMode)
        {
            return;
        }

        sermonWithinSearchAppliedText = queryText;
        sermonWithinSearchAppliedSermonId = focusedId;
        // 1.0.13 phase 3, level 2: a number goes to that paragraph; a phrase lists the exact
        // paragraphs holding it, in the order of the sermon. Nothing is projected before Enter.
        var inSermon = focusedSermonParagraphs.Where(paragraph => paragraph.SermonId == focusedId.Value).ToList();
        var found = SermonPhraseSearch.FindInSermon(
            inSermon.Select(paragraph => (paragraph.ParagraphNumber, paragraph.FullParagraphText)).ToList(), queryText);
        var typedNumber = queryText.Trim().TrimStart('§', '#').Trim();
        if (typedNumber.Length is > 0 and <= 4 && typedNumber.All(char.IsDigit))
        {
            // 1.0.14: the number printed in the PDF. Two places when the PDF prints it twice.
            var targets = FindByPrintedNumber(inSermon, int.Parse(typedNumber, CultureInfo.InvariantCulture));
            var target = targets.FirstOrDefault();
            MarkMatches([], string.Empty);
            sermonWithinMatches = targets;
            sermonWithinMatchIndex = target is null ? -1 : 0;
            OnPropertyChanged(nameof(FocusedSermonMatchCount));
            if (target is null)
            {
                SermonWithinSearchStatus = Loc.F("SermonFind_NoParagraph", typedNumber);
            }
            else
            {
                SelectedParagraph = target;
                findChosenParagraphId = target.ParagraphId;
                PrintedNumberChoices = targets.Count > 1
                    ? targets.Select((paragraph, index) => new PrintedNumberChoice(paragraph, index + 1, targets.Count)).ToList()
                    : [];
                SermonWithinSearchStatus = targets.Count > 1
                    ? Loc.F("SermonFind_NumberTwice", typedNumber, targets.Count)
                    : Loc.F("SermonFind_GoTo", target.NumberText);
            }

            RaiseSermonWithinSearchCommandStates();
            return;
        }

        sermonWithinMatches = found.Paragraphs
            .Select(match => inSermon.FirstOrDefault(paragraph => paragraph.ParagraphNumber == match.Number))
            .OfType<ParagraphResultViewModel>()
            .ToList();
        MarkMatches(sermonWithinMatches, queryText);
        OnPropertyChanged(nameof(FocusedSermonMatchCount));

        if (sermonWithinMatches.Count == 0)
        {
            SermonWithinSearchStatus = Loc.F("Msg_NoMatchesInSermon", BuildSermonIdentity(readingSermon));
            RaiseSermonWithinSearchCommandStates();
            return;
        }

        // The paragraph the operator was on stays chosen if it holds the words; else the first match.
        // A paragraph chosen by the find bar for the letters typed before ("ki" of "king") does not count.
        if (SelectedParagraph?.ParagraphId != findChosenParagraphId)
        {
            findAnchorParagraphId = SelectedParagraph?.ParagraphId;
        }

        var selectedIndex = sermonWithinMatches.FindIndex(match => match.ParagraphId == findAnchorParagraphId);
        sermonWithinMatchIndex = selectedIndex >= 0 ? selectedIndex : 0;
        SelectCurrentSermonWithinMatch();
        RaiseSermonWithinSearchCommandStates();
    }

    /// <summary>
    /// The paragraphs carrying this printed number. The PDF never prints "1" on an opening
    /// paragraph; "1" then goes to the opening, which is shown as having no printed number.
    /// </summary>
    internal static List<ParagraphResultViewModel> FindByPrintedNumber(IReadOnlyList<ParagraphResultViewModel> inSermon, int typed)
    {
        var found = inSermon.Where(paragraph => PrintedParagraphNumbers.Answers(paragraph.ParagraphId, paragraph.ParagraphNumber, typed)).ToList();
        if (found.Count == 0 && typed == 1 &&
            inSermon.FirstOrDefault() is { } opening &&
            PrintedParagraphNumbers.For(opening.ParagraphId) is { Numbers.Count: 0 })
        {
            found.Add(opening);
        }

        return found;
    }

    private void InvalidateSermonWithinSearchResults(string queryText)
    {
        sermonWithinMatches = [];
        PrintedNumberChoices = [];
        sermonWithinSearchAppliedText = string.Empty;
        sermonWithinSearchAppliedSermonId = null;
        sermonWithinMatchIndex = -1;

        OnPropertyChanged(nameof(FocusedSermonMatchCount));
        SermonWithinSearchStatus = focusedSermonId is null
            ? Loc.T("Msg_OpenSermonToFind")
            : string.IsNullOrWhiteSpace(queryText)
                ? Loc.T("Msg_FindInSermon")
                : Loc.T("Msg_SearchingSermon");

        RaiseSermonWithinSearchCommandStates();
    }

    private async Task<bool> EnsureCurrentSermonWithinMatchesAsync()
    {
        if (!IsCurrentSermonWithinSearchResultSet())
        {
            await ApplySermonWithinSearchNowAsync();
        }

        return IsCurrentSermonWithinSearchResultSet() && sermonWithinMatches.Count > 0;
    }

    private async Task ApplySermonWithinSearchNowAsync()
    {
        sermonWithinSearchDebounce?.Cancel();
        var version = Interlocked.Increment(ref sermonWithinSearchRequestVersion);
        await ApplySermonWithinSearchAsync(SermonWithinSearchText, version);
    }

    private bool CanNavigateSermonWithinMatches()
    {
        return IsCurrentSermonWithinSearchResultSet() && sermonWithinMatches.Count > 0;
    }

    private bool IsCurrentSermonWithinSearchResultSet()
    {
        return string.Equals(sermonWithinSearchAppliedText, SermonWithinSearchText, StringComparison.Ordinal) &&
               sermonWithinSearchAppliedSermonId == focusedSermonId &&
               isSermonReadingMode;
    }

    private async Task SelectNextSermonWithinMatchAsync()
    {
        if (!await EnsureCurrentSermonWithinMatchesAsync())
        {
            return;
        }

        sermonWithinMatchIndex = MatchFromHere(forward: true);
        SelectCurrentSermonWithinMatch();
        findAnchorParagraphId = SelectedParagraph?.ParagraphId;
    }

    private async Task SelectPreviousSermonWithinMatchAsync()
    {
        if (!await EnsureCurrentSermonWithinMatchesAsync())
        {
            return;
        }

        sermonWithinMatchIndex = MatchFromHere(forward: false);
        SelectCurrentSermonWithinMatch();
        findAnchorParagraphId = SelectedParagraph?.ParagraphId;
    }

    /// <summary>
    /// The match after (or before) the paragraph the operator is on, also when they moved to another
    /// paragraph since; after the last one, the first again.
    /// </summary>
    private int MatchFromHere(bool forward)
    {
        var count = sermonWithinMatches.Count;
        var here = SelectedParagraph?.ParagraphId;
        var index = sermonWithinMatches.FindIndex(match => match.ParagraphId == here);
        if (index >= 0)
        {
            return (index + (forward ? 1 : count - 1)) % count;
        }

        int Place(int? id) => focusedSermonParagraphs.FindIndex(paragraph => paragraph.ParagraphId == id);
        var place = Place(here);
        var found = forward
            ? sermonWithinMatches.FindIndex(match => Place(match.ParagraphId) > place)
            : sermonWithinMatches.FindLastIndex(match => Place(match.ParagraphId) < place);
        return found >= 0 ? found : forward ? 0 : count - 1;
    }

    private void SelectCurrentSermonWithinMatch()
    {
        if (sermonWithinMatchIndex < 0 || sermonWithinMatchIndex >= sermonWithinMatches.Count)
        {
            return;
        }

        var match = sermonWithinMatches[sermonWithinMatchIndex];
        if (focusedSermonId is null || match.SermonId != focusedSermonId.Value)
        {
            return;
        }

        SelectedParagraph = focusedSermonParagraphs.FirstOrDefault(paragraph => paragraph.ParagraphId == match.ParagraphId) ?? match;
        findChosenParagraphId = SelectedParagraph?.ParagraphId;
        SermonWithinSearchStatus = BuildSermonWithinMatchStatus(SelectedParagraph!);
    }

    private void ReplaceParagraphResultsForSelectedSermon(
        IReadOnlyList<ParagraphResultViewModel> paragraphs,
        int? preferredParagraphId)
    {
        ParagraphResults.ReplaceAll(paragraphs.OrderBy(paragraph => paragraph.ParagraphNumber));

        if (ParagraphResults.Count == 0)
        {
            SelectedParagraph = null;
            return;
        }

        SelectedParagraph = preferredParagraphId is null
            ? SelectedParagraph is not null
                ? ParagraphResults.FirstOrDefault(paragraph => paragraph.ParagraphId == SelectedParagraph.ParagraphId) ??
                  ParagraphResults.FirstOrDefault()
                : ParagraphResults.FirstOrDefault()
            : ParagraphResults.FirstOrDefault(paragraph => paragraph.ParagraphId == preferredParagraphId.Value) ??
              ParagraphResults.FirstOrDefault();
    }

    private string BuildSermonWithinMatchStatus(ParagraphResultViewModel paragraph)
    {
        var matchCountText = sermonWithinMatches.Count == 1
            ? Loc.T("Msg_OneMatch")
            : Loc.F("Msg_ManyMatches", sermonWithinMatches.Count);
        // "3 results: §12, §45, §88 - paragraph 45 selected. Enter: project"
        var numbers = string.Join(", ", sermonWithinMatches.Take(15).Select(match => "§" + match.NumberText)) +
                      (sermonWithinMatches.Count > 15 ? ", …" : string.Empty);
        return Loc.F("SermonFind_Status", matchCountText, numbers, paragraph.NumberText);
    }

    private static string BuildSermonIdentity(SermonResultViewModel sermon)
    {
        var parts = new List<string> { sermon.Title };
        if (!string.IsNullOrWhiteSpace(sermon.SermonCode))
        {
            parts.Add(sermon.SermonCode);
        }

        if (sermon.Year > 0)
        {
            parts.Add(sermon.Year.ToString(CultureInfo.InvariantCulture));
        }

        return string.Join(" | ", parts);
    }

    private static string BuildSermonIdentity(ParagraphResultViewModel paragraph)
    {
        var parts = new List<string> { paragraph.SermonTitle };
        if (!string.IsNullOrWhiteSpace(paragraph.SermonCode))
        {
            parts.Add(paragraph.SermonCode);
        }

        if (paragraph.Year > 0)
        {
            parts.Add(paragraph.Year.ToString(CultureInfo.InvariantCulture));
        }

        return string.Join(" | ", parts);
    }

    private static string CreateSearchStatusSnippet(string text)
    {
        var snippet = string.Join(' ', text.Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        return snippet.Length <= 110 ? snippet : $"{snippet[..110].TrimEnd()}...";
    }

    private static string CreateSearchStatusSnippet(string text, string queryText)
    {
        var terms = SermonTextSearchPattern.TokenizeNormalized(SermonTextSearchPattern.NormalizeForSearch(queryText));
        var firstTerm = terms.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstTerm))
        {
            return CreateSearchStatusSnippet(text);
        }

        var index = text.IndexOf(firstTerm, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return CreateSearchStatusSnippet(text);
        }

        var start = Math.Max(0, index - 55);
        var length = Math.Min(170, text.Length - start);
        var snippet = string.Join(' ', text.Substring(start, length).Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return $"{(start > 0 ? "..." : string.Empty)}{snippet}{(start + length < text.Length ? "..." : string.Empty)}";
    }

    private void ClearSermonWithinSearch()
    {
        ClearSermonWithinSearch(resetText: true);
    }

    private void ClearSermonWithinSearch(bool resetText)
    {
        sermonWithinSearchDebounce?.Cancel();
        Interlocked.Increment(ref sermonWithinSearchRequestVersion);
        sermonWithinMatches = [];
        PrintedNumberChoices = [];
        sermonWithinSearchAppliedText = string.Empty;
        sermonWithinSearchAppliedSermonId = null;
        sermonWithinMatchIndex = -1;
        OnPropertyChanged(nameof(FocusedSermonMatchCount));
        SermonWithinSearchStatus = focusedSermonId is null
            ? Loc.T("Msg_OpenSermonToFind")
            : Loc.T("Msg_FindInSermon");
        MarkMatches([], string.Empty);

        if (resetText && !string.IsNullOrEmpty(sermonWithinSearchText))
        {
            sermonWithinSearchText = string.Empty;
            OnPropertyChanged(nameof(SermonWithinSearchText));
        }

        RaiseSermonWithinSearchCommandStates();
    }

    private async Task OpenSermonAsync(SermonResultViewModel? sermon)
    {
        sermon ??= SelectedSermon;
        if (sermon is null)
        {
            StatusText = Loc.T("Msg_SelectSermonThenChooseOpen");
            return;
        }

        if (SelectedSermon?.SermonId != sermon.SermonId)
        {
            SelectedSermon = sermon;
        }

        var preferredParagraphId = SelectedParagraph?.SermonId == sermon.SermonId
            ? SelectedParagraph.ParagraphId
            : (int?)null;

        searchDebounce?.Cancel();
        Interlocked.Increment(ref searchRequestVersion);
        focusedSermonId = sermon.SermonId;
        focusedSermon = sermon;
        focusedSermonParagraphs = [];
        OnPropertyChanged(nameof(FocusedSermonId));
        OnPropertyChanged(nameof(FocusedSermonParagraphCount));
        OnPropertyChanged(nameof(SermonReadingHeader));
        OnPropertyChanged(nameof(SermonReadingMeta));
        IsSermonReadingMode = true;
        ClearSermonWithinSearch(resetText: true);

        try
        {
            var opening = Stopwatch.StartNew();
            var paragraphs = await LoadSermonParagraphsAsync(sermon.SermonId);
            var loadedMilliseconds = opening.ElapsedMilliseconds;
            if (focusedSermonId != sermon.SermonId || !isSermonReadingMode)
            {
                return;
            }

            focusedSermonParagraphs = paragraphs
                .Where(paragraph => paragraph.SermonId == sermon.SermonId)
                .OrderBy(paragraph => paragraph.ParagraphNumber)
                .ThenBy(paragraph => paragraph.ParagraphId)
                .ToList();
            OnPropertyChanged(nameof(FocusedSermonParagraphCount));
            ReplaceParagraphResultsForSelectedSermon(focusedSermonParagraphs, preferredParagraphId);
            // Opened from a search: the paragraphs that search found keep its words highlighted.
            var hits = allParagraphResults.Where(result => result.SermonId == sermon.SermonId).Select(result => result.ParagraphId).ToHashSet();
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                MarkMatches(focusedSermonParagraphs.Where(paragraph => hits.Contains(paragraph.ParagraphId)).ToList(), SearchText);
            }

            StatusText = ParagraphResults.Count == 0
                ? Loc.F("Msg_SermonNoParagraphs", sermon.Title)
                : Loc.F("Msg_ReadingSermon", sermon.Title, ParagraphResults.Count);
            _ = System.Windows.Application.Current?.Dispatcher.BeginInvoke(
                () => App.LogStartupMessage($"Sermon opened: {sermon.SermonCode}, {paragraphs.Count} paragraphs, loaded {loadedMilliseconds} ms, shown {opening.ElapsedMilliseconds} ms."),
                System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
        catch (Exception ex)
        {
            focusedSermonId = null;
            focusedSermon = null;
            focusedSermonParagraphs = [];
            IsSermonReadingMode = false;
            OnPropertyChanged(nameof(FocusedSermonId));
            OnPropertyChanged(nameof(FocusedSermonParagraphCount));
            OnPropertyChanged(nameof(SermonReadingHeader));
            OnPropertyChanged(nameof(SermonReadingMeta));
            StatusText = Loc.F("Msg_SermonOpenFailed", ex.Message);
        }
    }

    private void BackToSermonSearchResults()
    {
        if (!IsSermonReadingMode)
        {
            return;
        }

        var sermonId = focusedSermonId;
        var selectedParagraphId = SelectedParagraph?.ParagraphId;
        ClearSermonWithinSearch(resetText: true);
        IsSermonReadingMode = false;
        focusedSermonId = null;
        focusedSermon = null;
        focusedSermonParagraphs = [];
        OnPropertyChanged(nameof(FocusedSermonId));
        OnPropertyChanged(nameof(FocusedSermonParagraphCount));
        OnPropertyChanged(nameof(SermonReadingHeader));
        OnPropertyChanged(nameof(SermonReadingMeta));

        var preferredMatchId = selectedParagraphId is not null &&
                               allParagraphResults.Any(paragraph => paragraph.ParagraphId == selectedParagraphId.Value)
            ? selectedParagraphId
            : allParagraphResults.FirstOrDefault(paragraph => paragraph.SermonId == sermonId)?.ParagraphId;
        RefreshParagraphResultsForSelectedSermon(preferredMatchId);
        StatusText = string.IsNullOrWhiteSpace(SearchText)
            ? Loc.T("Msg_BackToResults")
            : Loc.F("Msg_BackToResultsFor", SearchText.Trim());
    }

    private async void SelectPreviousParagraph()
    {
        if (IsBibleMode)
        {
            await MoveBibleSelectionAsync(-1);
            return;
        }

        if (IsSongsMode)
        {
            MoveSongSection(-1);
            return;
        }

        await MoveSelectionAsync(-1);
    }

    private async void SelectNextParagraph()
    {
        if (IsBibleMode)
        {
            await MoveBibleSelectionAsync(1);
            return;
        }

        if (IsSongsMode)
        {
            MoveSongSection(1);
            return;
        }

        await MoveSelectionAsync(1);
    }

    private Task MoveSelectionAsync(int offset)
    {
        var currentParagraph = SelectedParagraph;
        if (currentParagraph is null || focusedSermonId is null || currentParagraph.SermonId != focusedSermonId.Value)
        {
            return Task.CompletedTask;
        }

        var shouldUpdateLive = ProjectionNavigationRules.ShouldUpdateLiveSermonParagraph(
                                   IsProjectionOpen,
                                   ActiveProjectionContent,
                                   focusedSermonId.Value,
                                   currentParagraph.ParagraphId);
        var currentIndex = focusedSermonParagraphs.FindIndex(paragraph => paragraph.ParagraphId == currentParagraph.ParagraphId);
        var nextIndex = currentIndex + offset;
        if (currentIndex < 0 || nextIndex < 0 || nextIndex >= focusedSermonParagraphs.Count)
        {
            StatusText = offset > 0
                ? Loc.T("Msg_LastParagraph")
                : Loc.T("Msg_FirstParagraph");
            return Task.CompletedTask;
        }

        SelectedParagraph = focusedSermonParagraphs[nextIndex];
        if (shouldUpdateLive)
        {
            if (TrySetLiveProjection(CreateSermonSnapshot(SelectedParagraph)))
            {
                StatusText = Loc.F("Msg_ProjectingParagraph", SelectedParagraph.NumberText);
            }
        }
        else
        {
            StatusText = Loc.F("Msg_SelectedParagraph", SelectedParagraph.NumberText);
        }

        return Task.CompletedTask;
    }

    private async Task MoveBibleSelectionAsync(int offset)
    {
        var currentVerse = SelectedBibleVerse;
        if (currentVerse is null)
        {
            return;
        }

        var shouldUpdateLive = ProjectionNavigationRules.ShouldUpdateLiveBibleVerse(
            IsProjectionOpen,
            ActiveProjectionContent,
            currentVerse.TranslationId,
            currentVerse.TranslationAbbreviation,
            currentVerse.VerseId);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var verseQuery = dbContext.BibleVerses
                .AsNoTracking()
                .Include(verse => verse.BibleBook)
                .Include(verse => verse.BibleTranslation)
                .Where(verse =>
                    verse.TranslationId == currentVerse.TranslationId &&
                    verse.BookId == currentVerse.BookId &&
                    verse.Chapter == currentVerse.Chapter);

            verseQuery = offset > 0
                ? verseQuery.Where(verse => verse.Verse > currentVerse.Verse)
                    .OrderBy(verse => verse.Verse)
                : verseQuery.Where(verse => verse.Verse < currentVerse.Verse)
                    .OrderByDescending(verse => verse.Verse);

            var adjacentVerse = await verseQuery
                .Select(verse => new BibleSearchResult(
                    verse.Id,
                    verse.TranslationId,
                    verse.BibleTranslation!.Name,
                    verse.BibleTranslation.Abbreviation,
                    verse.BookId,
                    verse.BibleBook!.Name,
                    verse.BibleBook.BookOrder,
                    verse.Chapter,
                    verse.Verse,
                    verse.Text))
                .FirstOrDefaultAsync();

            if (adjacentVerse is null)
            {
                StatusText = offset > 0
                    ? Loc.T("Msg_LastVerse")
                    : Loc.T("Msg_FirstVerse");
                return;
            }

            var viewModel = new BibleVerseResultViewModel(adjacentVerse);
            var existing = BibleResults.FirstOrDefault(result => result.VerseId == viewModel.VerseId);
            if (existing is null)
            {
                BibleResults.Add(viewModel);
                existing = viewModel;
            }

            var existingNavigationItem = BibleNavigationItems.FirstOrDefault(item => item.Verse?.VerseId == existing.VerseId);
            if (existingNavigationItem is null)
            {
                existingNavigationItem = BibleNavigationItemViewModel.ForVerse(existing);
                BibleNavigationItems.Add(existingNavigationItem);
            }

            SelectedBibleNavigationItem = existingNavigationItem;
            SelectedBibleVerse = existing;
            if (shouldUpdateLive)
            {
                if (TrySetLiveProjection(CreateBibleSnapshot(existing)))
                {
                    StatusText = Loc.F("Msg_ProjectingVerse", existing.ReferenceDisplay, existing.TranslationAbbreviation);
                }
            }
            else
            {
                StatusText = Loc.F("Msg_SelectedItem", SelectedBibleVerse.ReferenceDisplay);
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible verse navigation failed.", ex);
            StatusText = Loc.F("Msg_BibleMoveFailed", ex.Message);
        }
    }

    private void MoveSongSection(int offset)
    {
        if (SelectedSongSection is null || SongSections.Count == 0)
        {
            return;
        }

        var currentSection = SelectedSongSection;
        var shouldUpdateLive = SelectedSong is not null &&
                               ProjectionNavigationRules.ShouldUpdateLiveSongSection(
                                   IsProjectionOpen,
                                   ActiveProjectionContent,
                                   SelectedSong.SongId,
                                   SelectedSong.Title,
                                   currentSection.SectionId);

        var currentIndex = SongSections.IndexOf(currentSection);
        var nextIndex = currentIndex < 0
            ? 0
            : Math.Clamp(currentIndex + offset, 0, SongSections.Count - 1);

        if (nextIndex == currentIndex)
        {
            StatusText = offset > 0
                ? Loc.T("Msg_LastSongSection")
                : Loc.T("Msg_FirstSongSection");
            return;
        }

        SelectedSongSection = SongSections[nextIndex];
        if (shouldUpdateLive && SelectedSong is not null)
        {
            if (TrySetLiveProjection(CreateSongSnapshot(SelectedSong, SelectedSongSection)))
            {
                StatusText = Loc.F("Msg_ProjectingSong", SelectedSong.Title, SelectedSongSection.SectionLabel);
            }
        }
        else
        {
            StatusText = Loc.F("Msg_SelectedItem", SelectedSongSection.SectionLabel);
        }
    }

    private void CopySelectedParagraph()
    {
        if (IsBibleMode)
        {
            if (SelectedBibleVerse is null)
            {
                StatusText = Loc.T("Msg_PleaseSelectBibleVerseCopying");
                return;
            }

            Clipboard.SetText(
                $"{SelectedBibleVerse.ReferenceDisplay} {SelectedBibleVerse.TranslationAbbreviation}{Environment.NewLine}{SelectedBibleVerse.Text}");
            StatusText = Loc.T("Msg_BibleVerseCopied");
            return;
        }

        if (IsSongsMode)
        {
            if (SelectedSong is null || SelectedSongSection is null)
            {
                StatusText = Loc.T("Msg_PleaseSelectSongSectionCopying");
                return;
            }

            Clipboard.SetText(
                $"{SelectedSong.Title} - {SelectedSongSection.SectionLabel}{Environment.NewLine}{SelectedSongSection.Text}");
            StatusText = Loc.T("Msg_SongSectionCopied");
            return;
        }

        if (SelectedParagraph is null)
        {
            return;
        }

        Clipboard.SetText(SelectedParagraph.FullParagraphText);
        StatusText = Loc.T("Msg_ParagraphCopied");
    }

    private async void ProjectSelectedParagraph()
    {
        if (IsBibleMode)
        {
            await ProjectCurrentBibleSelectionAsync();
            return;
        }

        if (IsSongsMode)
        {
            await ProjectCurrentSongSelectionAsync();
            return;
        }

        if (SelectedParagraph is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectParagraphProjecting");
            return;
        }

        await ProjectCurrentSelectionAsync(recordHistory: true);
    }

    public void SetProjectionOpen(bool isOpen, ProjectionDisplayTarget? displayTarget = null)
    {
        if (displayTarget is not null &&
            !string.Equals(projectionOpenDisplayText, displayTarget.StatusDisplayName, StringComparison.Ordinal))
        {
            projectionOpenDisplayText = displayTarget.StatusDisplayName;
            OnPropertyChanged(nameof(ProjectionStatusText));
        }

        IsProjectionOpen = isOpen;

        if (!isOpen)
        {
            ActiveProjectionContent = null;
            EndFreePageProjectionForLibraryContent();
            ClearProjectionPageState();
            if (StatusText.StartsWith("Projecting ", StringComparison.Ordinal))
            {
                StatusText = Loc.T("Msg_Ready");
            }
        }
    }

    public void ReportProjectionOpened(
        ProjectionDisplayTarget displayTarget,
        bool isTest,
        bool isWindowedPreview = false,
        bool isAdaptiveWindowed = false)
    {
        SetProjectionOpen(true, displayTarget);

        var messagePrefix = isTest
            ? isWindowedPreview ? "Projection test preview opened" : "Projection test opened"
            : isWindowedPreview
                ? "Projection preview opened"
                : isAdaptiveWindowed
                    ? "Projection opened in windowed mode"
                    : "Projection opened";
        var openedKey = isTest
            ? isWindowedPreview ? "Msg_ProjectionTestPreviewOpened" : "Msg_ProjectionTestOpened"
            : isWindowedPreview
                ? "Msg_ProjectionPreviewOpened"
                : isAdaptiveWindowed
                    ? "Msg_ProjectionOpenedWindowed"
                    : "Msg_ProjectionOpened";
        StatusText = Loc.F(openedKey, displayTarget.StatusDisplayName, displayTarget.ScreenCount, displayTarget.BoundsDisplay);

        App.LogStartupMessage(
            $"{messagePrefix}." +
            $"{Environment.NewLine}Screens detected: {displayTarget.ScreenCount:N0}" +
            $"{Environment.NewLine}Selected display: {displayTarget.StatusDisplayName}" +
            $"{Environment.NewLine}Device: {displayTarget.DeviceName}" +
            $"{Environment.NewLine}Bounds: {displayTarget.BoundsDisplay}" +
            $"{Environment.NewLine}Windowed output: {isWindowedPreview || isAdaptiveWindowed}" +
            $"{Environment.NewLine}Preference: {SelectedProjectionDisplayOption?.Label ?? "Auto"}");
    }

    public void ReportProjectionPageState(int pageIndex, int pageCount)
    {
        var normalizedPageCount = Math.Max(0, pageCount);
        var normalizedPageIndex = normalizedPageCount == 0
            ? 0
            : Math.Clamp(pageIndex, 0, normalizedPageCount - 1);

        var changed = projectionPageIndex != normalizedPageIndex ||
                      projectionPageCount != normalizedPageCount;

        projectionPageIndex = normalizedPageIndex;
        projectionPageCount = normalizedPageCount;

        if (changed)
        {
            OnPropertyChanged(nameof(HasProjectionPages));
            OnPropertyChanged(nameof(ProjectionPageIndicatorText));
            RaiseProjectionPageCommandStates();
        }
    }

    /// <summary>
    /// Called before the projection window shows another page of the same text: a page is a new
    /// slide, so an A-, A+ or Auto pressed meanwhile applies to it. True when the size changes.
    /// </summary>
    public bool TakeTextSizeForNextPage()
    {
        if (nextProjectionFontScaleStep is not { } step)
        {
            return false;
        }

        nextProjectionFontScaleStep = null;
        var changed = step != projectionFontScaleStep;
        projectionFontScaleStep = step;
        RaiseProjectionTextSizeProperties();
        return changed;
    }

    public void ClearProjectionPageState()
    {
        ReportProjectionPageState(0, 0);
    }

    public ProjectionDisplayTarget ResolveProjectionDisplayTarget()
    {
        return ProjectionDisplayService.ResolveTarget(SelectedProjectionDisplayOption?.PreferenceKey);
    }

    public ProjectionDisplayTarget ResolveLiveProjectionDisplayTarget()
    {
        return ProjectionDisplayService.ResolveLiveProjectionTarget(SelectedProjectionDisplayOption?.PreferenceKey);
    }

    public async Task ProjectSelectedSavedParagraphAsync()
    {
        if (SelectedParagraph is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectParagraphProjecting");
            return;
        }

        await ProjectCurrentSelectionAsync(recordHistory: true);
    }

    public async Task ProjectSavedParagraphAsync(SavedParagraphViewModel? savedParagraph)
    {
        if (savedParagraph is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectSavedParagraphProjecting");
            return;
        }

        // Only the saved paragraph itself may reach the screen. When it can no longer be loaded,
        // the previous selection must not be projected in its place.
        if (!await SelectSavedParagraphAsync(savedParagraph.ParagraphId) ||
            SelectedParagraph?.ParagraphId != savedParagraph.ParagraphId)
        {
            return;
        }

        await ProjectCurrentSelectionAsync(recordHistory: true);
    }

    public async Task ProjectBibleFavoriteAsync(BibleFavoriteVerseViewModel? favorite)
    {
        if (favorite is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectBibleFavoriteProjecting");
            return;
        }

        SelectBibleFavorite(favorite);
        await ProjectCurrentBibleSelectionAsync();
    }

    private void SelectBibleFavorite(BibleFavoriteVerseViewModel favorite)
    {
        SelectBibleVerse(CreateBibleVerseResult(favorite));
        selectedBibleVerseIsFavorite = true;
        OnPropertyChanged(nameof(FavoriteButtonText));
        StatusText = Loc.F("Msg_SelectedItem", favorite.ReferenceDisplay);
    }

    /// <summary>Shows a verse in the preview without a search (favorites, "Already projected").</summary>
    private void SelectBibleVerse(BibleVerseResultViewModel verse)
    {
        var existingVerse = BibleResults.FirstOrDefault(result => result.VerseId == verse.VerseId);
        if (existingVerse is null)
        {
            BibleResults.Add(verse);
            existingVerse = verse;
        }

        var existingNavigationItem = BibleNavigationItems.FirstOrDefault(item => item.Verse?.VerseId == existingVerse.VerseId);
        if (existingNavigationItem is null)
        {
            existingNavigationItem = BibleNavigationItemViewModel.ForVerse(existingVerse);
            BibleNavigationItems.Add(existingNavigationItem);
        }

        IsBibleMode = true;
        SelectedBibleNavigationItem = existingNavigationItem;
        SelectedBibleVerse = existingVerse;
    }

    private void CopyBibleFavorite(BibleFavoriteVerseViewModel? favorite)
    {
        if (favorite is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectBibleFavoriteCopying");
            return;
        }

        Clipboard.SetText($"{favorite.ReferenceDisplay} {favorite.TranslationAbbreviation}{Environment.NewLine}{favorite.Text}");
        StatusText = Loc.F("Msg_CopiedItem", favorite.ReferenceDisplay);
    }

    private static BibleVerseResultViewModel CreateBibleVerseResult(BibleFavoriteVerseViewModel favorite)
    {
        return new BibleVerseResultViewModel(new BibleSearchResult(
            favorite.VerseId,
            favorite.TranslationId,
            favorite.TranslationName,
            favorite.TranslationAbbreviation,
            favorite.BookId,
            favorite.BookName,
            favorite.BookOrder,
            favorite.Chapter,
            favorite.Verse,
            favorite.Text));
    }

    private async Task RemoveSavedFavoriteAsync(SavedParagraphViewModel? favorite)
    {
        if (favorite is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectFavoriteRemove");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            await dbContext.FavoriteParagraphs
                .Where(row => row.Id == favorite.Id)
                .ExecuteDeleteAsync();

            await LoadFavoritesAsync();
            if (SelectedParagraph?.ParagraphId == favorite.ParagraphId)
            {
                SelectedParagraph.IsFavorite = false;
                OnPropertyChanged(nameof(FavoriteButtonText));
            }

            StatusText = Loc.T("Msg_FavoriteRemoved");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Remove favorite failed.", ex);
            StatusText = Loc.F("Msg_FavoriteRemoveFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task RemoveBibleFavoriteAsync(BibleFavoriteVerseViewModel? favorite)
    {
        if (favorite is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectBibleFavoriteRemove");
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            await dbContext.BibleFavoriteVerses
                .Where(row => row.Id == favorite.Id)
                .ExecuteDeleteAsync();

            await LoadFavoritesAsync();
            if (SelectedBibleVerse?.VerseId == favorite.VerseId)
            {
                selectedBibleVerseIsFavorite = false;
                OnPropertyChanged(nameof(FavoriteButtonText));
            }

            StatusText = Loc.F("Msg_RemovedFromFavorites", favorite.ReferenceDisplay);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Remove Bible favorite failed.", ex);
            StatusText = Loc.F("Msg_BibleFavoriteRemoveFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task ProjectCurrentSelectionAsync(bool recordHistory)
    {
        if (SelectedParagraph is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectParagraphProjecting");
            return;
        }

        var paragraph = SelectedParagraph;
        var snapshot = CreateSermonSnapshot(paragraph);
        if (!TrySetLiveProjection(snapshot))
        {
            return;
        }

        if (recordHistory)
        {
            await RecordProjectionHistoryAsync(paragraph, SearchText);
        }

        if (!recordHistory)
        {
            StatusText = Loc.F("Msg_ProjectingParagraph", paragraph.NumberText);
        }

        ProjectRequested?.Invoke();
    }

    private Task ProjectCurrentBibleSelectionAsync()
    {
        if (SelectedBibleVerse is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectBibleVerseProjecting");
            return Task.CompletedTask;
        }

        var verse = SelectedBibleVerse;
        var snapshot = CreateBibleSnapshot(verse);

        if (!TrySetLiveProjection(snapshot))
        {
            return Task.CompletedTask;
        }

        StatusText = Loc.F("Msg_ProjectingVerse", verse.ReferenceDisplay, verse.TranslationAbbreviation);
        ProjectRequested?.Invoke();
        return Task.CompletedTask;
    }

    private Task ProjectCurrentSongSelectionAsync()
    {
        if (SelectedSong is null || SelectedSongSection is null)
        {
            StatusText = Loc.T("Msg_PleaseSelectSongSectionProjecting");
            return Task.CompletedTask;
        }

        var song = SelectedSong;
        var section = SelectedSongSection;
        var snapshot = CreateSongSnapshot(song, section);

        if (!TrySetLiveProjection(snapshot))
        {
            return Task.CompletedTask;
        }

        StatusText = Loc.F("Msg_ProjectingSong", song.Title, section.SectionLabel);
        ProjectRequested?.Invoke();
        return Task.CompletedTask;
    }

    private static ProjectedContentSnapshot CreateSermonSnapshot(ParagraphResultViewModel paragraph)
    {
        return new ProjectedContentSnapshot(
            ProjectionContentType.Sermon,
            paragraph.SermonTitle,
            paragraph.ParagraphLabel,
            paragraph.FullParagraphText)
        {
            SourceId = paragraph.SermonId,
            ItemId = paragraph.ParagraphId,
            ItemOrder = paragraph.ParagraphNumber,
            ItemNumber = paragraph.ParagraphNumber,
            SourceYear = paragraph.Year > 0 ? paragraph.Year : null,
            SourceKey = paragraph.SermonCode,
            MetadataText = paragraph.MetadataLine
        };
    }

    /// <summary>
    /// The only way content reaches the projection screen. Content without text is refused:
    /// the screen keeps what it shows and the operator reads why in the status bar.
    /// </summary>
    private bool TrySetLiveProjection(ProjectedContentSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.BodyText))
        {
            App.LogStartupMessage($"Projection refused: '{snapshot.Title}' {snapshot.Subtitle} has no text in the library.");
            StatusText = Loc.F("Msg_NothingProjectedNoText", snapshot.Title, snapshot.Subtitle);
            return false;
        }

        EndFreePageProjectionForLibraryContent();
        ActiveProjectionContent = snapshot;
        RecordProjectedToday(snapshot);
        return true;
    }

    private static ProjectedContentSnapshot CreateBibleSnapshot(BibleVerseResultViewModel verse)
    {
        return new ProjectedContentSnapshot(
            ProjectionContentType.Bible,
            verse.ReferenceDisplay,
            string.Empty,
            verse.Text)
        {
            SourceId = verse.TranslationId,
            ItemId = verse.VerseId,
            ItemOrder = verse.Verse,
            ItemNumber = verse.Verse,
            SourceKey = verse.TranslationAbbreviation
        };
    }

    private static ProjectedContentSnapshot CreateSongSnapshot(
        SongResultViewModel song,
        SongSectionViewModel section)
    {
        return new ProjectedContentSnapshot(
            ProjectionContentType.Song,
            song.Title,
            section.SectionLabel,
            section.Text)
        {
            SourceId = song.SongId,
            ItemId = section.SectionId,
            ItemOrder = section.SectionOrder,
            IsTitleSlide = section.SectionOrder <= 1,
            SourceKey = song.Title,
            Style = section.Style
        };
    }

    private async void ToggleFavorite()
    {
        if (IsBibleMode)
        {
            await ToggleBibleFavoriteAsync();
            return;
        }

        if (IsSongsMode)
        {
            StatusText = Loc.T("Msg_SongFavoritesNotYet");
            return;
        }

        if (SelectedParagraph is null)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var existingFavorite = await dbContext.FavoriteParagraphs
                .FirstOrDefaultAsync(
                    favorite => favorite.SermonParagraphId == SelectedParagraph.ParagraphId);

            if (existingFavorite is null)
            {
                dbContext.FavoriteParagraphs.Add(new FavoriteParagraph
                {
                    SermonParagraphId = SelectedParagraph.ParagraphId,
                    CreatedAt = DateTime.UtcNow,
                    Notes = string.Empty
                });

                SelectedParagraph.IsFavorite = true;
                StatusText = Loc.T("Msg_ParagraphAddedFavorites");
            }
            else
            {
                dbContext.FavoriteParagraphs.Remove(existingFavorite);
                SelectedParagraph.IsFavorite = false;
                StatusText = Loc.T("Msg_ParagraphRemovedFromFavorites");
            }

            await dbContext.SaveChangesAsync();
            await LoadFavoritesAsync();
            OnPropertyChanged(nameof(FavoriteButtonText));
        }
        catch (Exception ex)
        {
            StatusText = Loc.F("Msg_FavoriteUpdateFailed", ex.Message);
        }
    }

    private async Task ToggleBibleFavoriteAsync()
    {
        if (SelectedBibleVerse is null)
        {
            return;
        }

        try
        {
            IsDatabaseOperationRunning = true;
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var verseId = SelectedBibleVerse.VerseId;
            var existingFavorite = await dbContext.BibleFavoriteVerses
                .FirstOrDefaultAsync(favorite => favorite.BibleVerseId == verseId);

            if (existingFavorite is null)
            {
                dbContext.BibleFavoriteVerses.Add(new BibleFavoriteVerse
                {
                    BibleVerseId = verseId,
                    CreatedAt = DateTime.UtcNow,
                    Notes = string.Empty
                });

                selectedBibleVerseIsFavorite = true;
                StatusText = Loc.F("Msg_AddedFavorites", SelectedBibleVerse.ReferenceDisplay);
            }
            else
            {
                dbContext.BibleFavoriteVerses.Remove(existingFavorite);
                selectedBibleVerseIsFavorite = false;
                StatusText = Loc.F("Msg_RemovedFromFavorites", SelectedBibleVerse.ReferenceDisplay);
            }

            await dbContext.SaveChangesAsync();
            await LoadFavoritesAsync();
            OnPropertyChanged(nameof(FavoriteButtonText));
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible favorite update failed.", ex);
            StatusText = Loc.F("Msg_BibleFavoriteUpdateFailed", ex.Message);
        }
        finally
        {
            IsDatabaseOperationRunning = false;
        }
    }

    private async Task<bool> SelectSavedParagraphAsync(int paragraphId)
    {
        try
        {
            var paragraph = await LoadParagraphAsync(paragraphId);
            if (paragraph is null)
            {
                StatusText = Loc.T("Msg_SavedParagraphGone");
                return false;
            }

            ShowSavedParagraph(paragraph);
            StatusText = Loc.F("Msg_SelectedParagraph", paragraph.NumberText);
            return true;
        }
        catch (Exception ex)
        {
            App.LogStartupError("Saved paragraph could not be loaded.", ex);
            StatusText = Loc.F("Msg_SavedParagraphLoadFailed", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// A paragraph from Favorites, History or "Already projected". With a sermon open the results
    /// list refuses new rows, so Project did nothing there: the paragraph is now chosen inside the
    /// open sermon when it belongs to it, otherwise the open sermon is closed first.
    /// </summary>
    private void ShowSavedParagraph(ParagraphResultViewModel paragraph)
    {
        if (isSermonReadingMode)
        {
            var open = focusedSermonId == paragraph.SermonId
                ? ParagraphResults.FirstOrDefault(candidate => candidate.ParagraphId == paragraph.ParagraphId)
                : null;
            if (open is not null)
            {
                // Cleared first: choosing the same paragraph again must also leave the Bible or the songs.
                SelectedParagraph = null;
                SelectedParagraph = open;
                return;
            }

            ExitSermonReadingModeForGlobalSearch();
        }

        SetResults([paragraph], paragraph.ParagraphId);
    }

    private async Task<ParagraphResultViewModel?> LoadParagraphAsync(int paragraphId)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var row = await dbContext.SermonParagraphs
            .AsNoTracking()
            .Where(paragraph => paragraph.Id == paragraphId && paragraph.Sermon!.ContentType != Sermon.NeedsReviewContentType)
            .Select(paragraph => new
            {
                ParagraphId = paragraph.Id,
                paragraph.SermonId,
                paragraph.ParagraphNumber,
                paragraph.Text,
                paragraph.PageNumber,
                SermonTitle = paragraph.Sermon!.Title,
                paragraph.Sermon.SermonCode,
                paragraph.Sermon.Year,
                paragraph.Sermon.SourceFilePath,
                AuthorDisplayName = paragraph.Sermon.Author == null
                    ? string.Empty
                    : paragraph.Sermon.Author.DisplayName,
                SourceDisplayName = paragraph.Sermon.ContentSource == null
                    ? string.Empty
                    : paragraph.Sermon.ContentSource.DisplayName,
                SourceType = paragraph.Sermon.ContentSource == null
                    ? string.Empty
                    : paragraph.Sermon.ContentSource.SourceType,
                ContentType = paragraph.Sermon.ContentType ?? string.Empty,
                paragraph.Sermon.Language,
                IsFavorite = paragraph.Favorites.Any()
            })
            .FirstOrDefaultAsync();

        if (row is null)
        {
            return null;
        }

        var result = new ParagraphResultViewModel(
            row.SermonId,
            row.ParagraphId,
            row.SermonTitle,
            row.SermonCode,
            row.Year,
            row.ParagraphNumber,
            CreatePreview(row.Text),
            row.Text,
            row.SourceFilePath,
            row.PageNumber,
            row.AuthorDisplayName,
            row.SourceDisplayName,
            row.SourceType,
            row.ContentType,
            row.Language)
        {
            IsFavorite = row.IsFavorite
        };

        return result;
    }

    private async Task<ParagraphResultViewModel?> LoadAdjacentParagraphAsync(
        ParagraphResultViewModel currentParagraph,
        int offset)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var query = dbContext.SermonParagraphs
            .AsNoTracking()
            .Where(paragraph => paragraph.SermonId == currentParagraph.SermonId && paragraph.Sermon!.ContentType != Sermon.NeedsReviewContentType);

        query = offset > 0
            ? query
                .Where(paragraph => paragraph.ParagraphNumber > currentParagraph.ParagraphNumber)
                .OrderBy(paragraph => paragraph.ParagraphNumber)
            : query
                .Where(paragraph => paragraph.ParagraphNumber < currentParagraph.ParagraphNumber)
                .OrderByDescending(paragraph => paragraph.ParagraphNumber);

        var paragraphId = await query
            .Select(paragraph => (int?)paragraph.Id)
            .FirstOrDefaultAsync();

        return paragraphId is null ? null : await LoadParagraphAsync(paragraphId.Value);
    }

    private async Task<List<ParagraphResultViewModel>> LoadSermonParagraphsAsync(
        int sermonId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var rows = await dbContext.SermonParagraphs
            .AsNoTracking()
            .Where(paragraph => paragraph.SermonId == sermonId && paragraph.Sermon!.ContentType != Sermon.NeedsReviewContentType)
            .OrderBy(paragraph => paragraph.ParagraphNumber)
            .Select(paragraph => new
            {
                ParagraphId = paragraph.Id,
                paragraph.SermonId,
                paragraph.ParagraphNumber,
                paragraph.Text,
                paragraph.PageNumber,
                SermonTitle = paragraph.Sermon!.Title,
                paragraph.Sermon.SermonCode,
                paragraph.Sermon.Year,
                paragraph.Sermon.SourceFilePath,
                AuthorDisplayName = paragraph.Sermon.Author == null
                    ? string.Empty
                    : paragraph.Sermon.Author.DisplayName,
                SourceDisplayName = paragraph.Sermon.ContentSource == null
                    ? string.Empty
                    : paragraph.Sermon.ContentSource.DisplayName,
                SourceType = paragraph.Sermon.ContentSource == null
                    ? string.Empty
                    : paragraph.Sermon.ContentSource.SourceType,
                ContentType = paragraph.Sermon.ContentType ?? string.Empty,
                paragraph.Sermon.Language,
                IsFavorite = paragraph.Favorites.Any()
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new ParagraphResultViewModel(
                row.SermonId,
                row.ParagraphId,
                row.SermonTitle,
                row.SermonCode,
                row.Year,
                row.ParagraphNumber,
                CreatePreview(row.Text),
                row.Text,
                row.SourceFilePath,
                row.PageNumber,
                row.AuthorDisplayName,
                row.SourceDisplayName,
                row.SourceType,
                row.ContentType,
                row.Language)
            {
                IsFavorite = row.IsFavorite
            })
            .ToList();
    }

    private async Task LoadFavoritesAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var language = ContentLanguageCode;
        var bibleLanguage = SelectedContentLanguage.BibleLanguageName;

        var favorites = await dbContext.FavoriteParagraphs
            .AsNoTracking()
            .Where(favorite => favorite.SermonParagraph != null &&
                               favorite.SermonParagraph.Sermon != null &&
                               favorite.SermonParagraph.Sermon.Language == language)
            .OrderByDescending(favorite => favorite.CreatedAt)
            .Select(favorite => new
            {
                favorite.Id,
                favorite.CreatedAt,
                ParagraphId = favorite.SermonParagraphId,
                favorite.SermonParagraph!.ParagraphNumber,
                Text = favorite.SermonParagraph.Text,
                SermonTitle = favorite.SermonParagraph.Sermon!.Title,
                favorite.SermonParagraph.Sermon.SermonCode,
                favorite.SermonParagraph.Sermon.Year,
                SourceName = favorite.SermonParagraph.Sermon.ContentSource != null
                    ? favorite.SermonParagraph.Sermon.ContentSource.Name
                    : null,
                SourceDisplayName = favorite.SermonParagraph.Sermon.ContentSource != null
                    ? favorite.SermonParagraph.Sermon.ContentSource.DisplayName
                    : null,
                AuthorDisplayName = favorite.SermonParagraph.Sermon.Author != null
                    ? favorite.SermonParagraph.Sermon.Author.DisplayName
                    : null,
                AuthorFullName = favorite.SermonParagraph.Sermon.Author != null
                    ? favorite.SermonParagraph.Sermon.Author.FullName
                    : null
            })
            .ToListAsync();

        FavoriteParagraphs.Clear();
        foreach (var favorite in favorites.Where(favorite =>
                     !IsHiddenFromChurchUi(favorite.SourceName, favorite.SourceDisplayName) &&
                     !IsDeferredFrankLibrary(favorite.AuthorFullName, favorite.AuthorDisplayName)))
        {
            FavoriteParagraphs.Add(new SavedParagraphViewModel(
                favorite.Id,
                favorite.ParagraphId,
                favorite.SermonTitle,
                favorite.SermonCode,
                favorite.Year,
                favorite.ParagraphNumber,
                CreatePreview(favorite.Text),
                favorite.CreatedAt,
                Loc.T("Fav_KindFavorite")));
        }

        var bibleFavorites = await dbContext.BibleFavoriteVerses
            .AsNoTracking()
            .Where(favorite => favorite.BibleVerse != null &&
                               favorite.BibleVerse.BibleTranslation != null &&
                               favorite.BibleVerse.BibleTranslation.Language == bibleLanguage)
            .OrderByDescending(favorite => favorite.CreatedAt)
            .ThenByDescending(favorite => favorite.Id)
            .Select(favorite => new
            {
                favorite.Id,
                favorite.CreatedAt,
                VerseId = favorite.BibleVerseId,
                favorite.BibleVerse!.TranslationId,
                TranslationName = favorite.BibleVerse.BibleTranslation!.Name,
                TranslationAbbreviation = favorite.BibleVerse.BibleTranslation.Abbreviation,
                favorite.BibleVerse.BookId,
                BookName = favorite.BibleVerse.BibleBook!.Name,
                favorite.BibleVerse.BibleBook.BookOrder,
                favorite.BibleVerse.Chapter,
                favorite.BibleVerse.Verse,
                favorite.BibleVerse.Text
            })
            .ToListAsync();

        BibleFavoriteVerses.Clear();
        foreach (var favorite in bibleFavorites)
        {
            BibleFavoriteVerses.Add(new BibleFavoriteVerseViewModel(
                favorite.Id,
                favorite.VerseId,
                favorite.TranslationId,
                favorite.TranslationName,
                favorite.TranslationAbbreviation,
                favorite.BookId,
                favorite.BookName,
                favorite.BookOrder,
                favorite.Chapter,
                favorite.Verse,
                favorite.Text,
                favorite.CreatedAt));
        }
    }

    private async Task ReloadAfterDatabaseRestoreAsync()
    {
        searchDebounce?.Cancel();
        selectedSermon = null;
        selectedParagraph = null;
        selectedFavoriteParagraph = null;
        selectedBibleFavoriteVerse = null;
        selectedHistoryParagraph = null;
        selectedContentSource = null;
        selectedBibleTranslation = null;
        selectedBibleVerse = null;
        selectedBibleNavigationItem = null;
        selectedSourceFilter = null;
        selectedBibleVerseIsFavorite = false;
        allParagraphResults = [];

        SermonResults.Clear();
        ParagraphResults.Clear();
        FavoriteParagraphs.Clear();
        BibleFavoriteVerses.Clear();
        ProjectionHistoryItems.Clear();
        ContentSources.Clear();
        BibleTranslations.Clear();
        BibleResults.Clear();
        BibleNavigationItems.Clear();
        SourceFilters.Clear();
        ResultCount = 0;
        IsBibleAvailable = false;
        IsBibleMode = false;
        SelectedSourceDetails = SourceDiagnosticsViewModel.None;

        OnPropertyChanged(nameof(SelectedSermon));
        OnPropertyChanged(nameof(SelectedParagraph));
        OnPropertyChanged(nameof(SelectedFavoriteParagraph));
        OnPropertyChanged(nameof(SelectedBibleFavoriteVerse));
        OnPropertyChanged(nameof(SelectedHistoryParagraph));
        OnPropertyChanged(nameof(SelectedContentSource));
        OnPropertyChanged(nameof(SelectedBibleTranslation));
        OnPropertyChanged(nameof(SelectedBibleVerse));
        OnPropertyChanged(nameof(SelectedBibleNavigationItem));
        OnPropertyChanged(nameof(SelectedSourceFilter));
        OnPropertyChanged(nameof(SelectedParagraphHeader));
        OnPropertyChanged(nameof(SelectedParagraphMeta));
        OnPropertyChanged(nameof(PreviewHeader));
        OnPropertyChanged(nameof(PreviewMeta));
        OnPropertyChanged(nameof(PreviewText));
        OnPropertyChanged(nameof(NextParagraphPreview));
        OnPropertyChanged(nameof(PreviewHighlightQuery));
        OnPropertyChanged(nameof(ProjectionParagraphTitle));
        OnPropertyChanged(nameof(ProjectionParagraphNumber));
        OnPropertyChanged(nameof(SelectedParagraphText));
        OnPropertyChanged(nameof(FavoriteButtonText));
        OnPropertyChanged(nameof(IsProjectionHistoryEmpty));
        OnPropertyChanged(nameof(IsFavoritesEmpty));
        OnPropertyChanged(nameof(HasFavorites));
        OnPropertyChanged(nameof(IsSermonFavoritesEmpty));
        OnPropertyChanged(nameof(IsBibleFavoritesEmpty));
        OnPropertyChanged(nameof(IsBibleResultsEmpty));

        await InitializeAsync();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            await SearchNowAsync();
        }

        RaiseCommandStates();
    }

    private async Task<FilterLoadResult> LoadFilterOptionsAsync(
        MessageFlowDbContext dbContext,
        int? preferredAuthorId = null,
        int? preferredSourceId = null,
        int? preferredYear = null)
    {
        var language = ContentLanguageCode;
        var linkedSourceRows = await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.ContentSourceId != null &&
                             sermon.Language == language)
            .Select(sermon => new
            {
                sermon.ContentSource!.Id,
                sermon.ContentSource.DisplayName,
                sermon.ContentSource.Name,
                sermon.ContentSource.LocalFolderPath
            })
            .Distinct()
            .ToListAsync();

        var visibleSourceRows = linkedSourceRows
            .Where(source => !IsHiddenFromChurchUi(source.Name, source.DisplayName, source.LocalFolderPath))
            .OrderBy(source => source.DisplayName)
            .ThenBy(source => source.Name)
            .ToList();

        // Resolve the two library ids here, where the source names are already loaded, so the
        // library pills do not depend on a second collection having loaded first.
        branhamSourceId = visibleSourceRows
            .FirstOrDefault(source => string.Equals(source.Name, BranhamSourceName, StringComparison.OrdinalIgnoreCase))
            ?.Id;
        frankSourceId = visibleSourceRows
            .FirstOrDefault(source => string.Equals(source.Name, FrankSourceName, StringComparison.OrdinalIgnoreCase))
            ?.Id;

        var linkedSources = visibleSourceRows
            .Select(source => new FilterOption(source.Id, source.DisplayName))
            .ToList();

        var visibleSourceIds = linkedSources
            .Select(source => source.Value!.Value)
            .ToArray();

        var linkedAuthorIds = await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.ContentSourceId != null &&
                             sermon.Language == language &&
                             visibleSourceIds.Contains(sermon.ContentSourceId.Value))
            .Select(sermon => sermon.AuthorId)
            .Distinct()
            .OrderBy(authorId => authorId)
            .ToListAsync();

        var authorRows = linkedAuthorIds.Count == 0
            ? []
            : await dbContext.Authors
                .AsNoTracking()
                .Where(author => linkedAuthorIds.Contains(author.Id))
                .Select(author => new
                {
                    author.Id,
                    author.FullName,
                    author.DisplayName
                })
                .ToListAsync();

        var authorLabels = authorRows
            .Select(author => new FilterOption(
                author.Id,
                CreateAuthorLabel(author.DisplayName, author.FullName, author.Id)))
            .ToDictionary(author => author.Value!.Value);

        var linkedAuthors = linkedAuthorIds
            .Select(authorId => authorLabels.TryGetValue(authorId, out var author)
                ? author
                : new FilterOption(authorId, CreateMissingAuthorLabel(authorId)))
            .OrderBy(author => author.Label)
            .ToList();

        var yearsQuery = dbContext.Sermons
            .AsNoTracking()
            .Where(sermon =>
                sermon.Year > 0 &&
                sermon.Language == language &&
                sermon.ContentSourceId != null &&
                visibleSourceIds.Contains(sermon.ContentSourceId.Value));

        // Years belong to the library the operator is looking at. Listing every Branham year while
        // Brother Frank is selected offers filters that can only ever return nothing. Guarded on
        // the id still being visible, because line "selectedSourceFilter = ..." below falls back to
        // All Sources when it is not, and the two must agree.
        if (preferredSourceId is not null && visibleSourceIds.Contains(preferredSourceId.Value))
        {
            yearsQuery = yearsQuery.Where(sermon => sermon.ContentSourceId == preferredSourceId.Value);
        }

        if (preferredAuthorId is not null)
        {
            yearsQuery = yearsQuery.Where(sermon => sermon.AuthorId == preferredAuthorId.Value);
        }

        var years = await yearsQuery
            .Select(sermon => sermon.Year)
            .Distinct()
            .OrderByDescending(year => year)
            .ToListAsync();

        AuthorFilters.Clear();
        AuthorFilters.Add(new FilterOption(null, Loc.T("Filter_AllAuthors")));
        foreach (var author in linkedAuthors)
        {
            AuthorFilters.Add(author);
        }

        YearFilters.Clear();
        YearFilters.Add(new FilterOption(null, Loc.T("Filter_AllYears")));
        foreach (var year in years)
        {
            YearFilters.Add(new FilterOption(year, year.ToString()));
        }

        SourceFilters.Clear();
        SourceFilters.Add(new FilterOption(null, Loc.T("Filter_AllSources")));
        foreach (var source in linkedSources)
        {
            SourceFilters.Add(source);
        }

        selectedAuthor = AuthorFilters.FirstOrDefault(author => author.Value == preferredAuthorId) ?? AuthorFilters[0];
        selectedSourceFilter = SourceFilters.FirstOrDefault(source => source.Value == preferredSourceId) ?? SourceFilters[0];
        selectedYear = YearFilters.FirstOrDefault(year => year.Value == preferredYear) ?? YearFilters[0];
        OnPropertyChanged(nameof(SelectedAuthor));
        OnPropertyChanged(nameof(SelectedSourceFilter));
        OnPropertyChanged(nameof(SelectedYear));
        RaiseLibrarySelectionChanged();

        App.LogStartupMessage(
            $"Loaded filter data. Authors: {linkedAuthors.Count}. Sources: {linkedSources.Count}. Years: {years.Count}.");

        return new FilterLoadResult(linkedAuthors.Count, linkedSources.Count, years.Count);
    }

    private async Task RefreshYearFiltersForAuthorAsync(int? authorId)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var language = ContentLanguageCode;

            var yearsQuery = dbContext.Sermons
                .AsNoTracking()
                .Where(sermon =>
                    sermon.Year > 0 &&
                    sermon.Language == language);

            if (authorId is not null)
            {
                yearsQuery = yearsQuery.Where(sermon => sermon.AuthorId == authorId.Value);
            }

            var years = await yearsQuery
                .Select(sermon => sermon.Year)
                .Distinct()
                .OrderByDescending(year => year)
                .ToListAsync();

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var currentYear = SelectedYear?.Value;
                YearFilters.Clear();
                YearFilters.Add(new FilterOption(null, Loc.T("Filter_AllYears")));
                foreach (var year in years)
                {
                    YearFilters.Add(new FilterOption(year, year.ToString()));
                }

                selectedYear = YearFilters.FirstOrDefault(year => year.Value == currentYear) ?? YearFilters[0];
                OnPropertyChanged(nameof(SelectedYear));
            });
        }
        catch (Exception ex)
        {
            App.LogStartupError("Failed to refresh year filters for author.", ex);
        }
    }

    /// <summary>
    /// Rebuilds the Year list for the library the operator has selected, so the dropdown only
    /// offers years that library actually holds. Scoped the same way as the search itself:
    /// content language, then the sources visible in the church UI, then the selected library.
    /// A null source means All Sources, which applies no library restriction.
    /// </summary>
    private async Task RefreshYearFiltersForSelectedSourceAsync(int? contentSourceId)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var language = ContentLanguageCode;
            var visibleSourceIds = VisibleContentSourceIds;

            var yearsQuery = dbContext.Sermons
                .AsNoTracking()
                .Where(sermon =>
                    sermon.Year > 0 &&
                    sermon.Language == language &&
                    sermon.ContentSourceId != null);

            if (visibleSourceIds is not null)
            {
                yearsQuery = yearsQuery.Where(sermon => visibleSourceIds.Contains(sermon.ContentSourceId!.Value));
            }

            if (contentSourceId is not null)
            {
                yearsQuery = yearsQuery.Where(sermon => sermon.ContentSourceId == contentSourceId.Value);
            }

            var years = await yearsQuery
                .Select(sermon => sermon.Year)
                .Distinct()
                .OrderByDescending(year => year)
                .ToListAsync();

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                // The operator may have changed library again while this query was running.
                if (SelectedSourceFilter?.Value != contentSourceId)
                {
                    return;
                }

                // Clearing the collection makes the bound ComboBox push a null selection back
                // through SelectedYear, which would exit reading mode and queue a stray search.
                // Two libraries often cover the same years, so skip the rebuild when nothing moved.
                var existingYears = YearFilters
                    .Where(option => option.Value is not null)
                    .Select(option => option.Value!.Value);
                if (existingYears.SequenceEqual(years))
                {
                    return;
                }

                var currentYear = SelectedYear?.Value;
                YearFilters.Clear();
                YearFilters.Add(new FilterOption(null, Loc.T("Filter_AllYears")));
                foreach (var year in years)
                {
                    YearFilters.Add(new FilterOption(year, year.ToString()));
                }

                selectedYear = YearFilters.FirstOrDefault(year => year.Value == currentYear) ?? YearFilters[0];
                OnPropertyChanged(nameof(SelectedYear));

                // The previously selected year may not exist in this library. Leaving it in place
                // would silently filter every result away, so it falls back to All Years and the
                // search is re-run against the widened filter.
                if (selectedYear.Value != currentYear)
                {
                    QueueSearch();
                }
            });
        }
        catch (Exception ex)
        {
            App.LogStartupError("Failed to refresh year filters for the selected library.", ex);
        }
    }

    private static async Task<bool> HasBrotherFrankPublicationMetadataDriftAsync(MessageFlowDbContext dbContext)
    {
        var publicationFolder = Path.Combine(
            Path.GetDirectoryName(MessageFlowDatabase.DefaultDatabasePath)!,
            "custom-library",
            "publications");

        var sourceRows = await dbContext.ContentSources
            .AsNoTracking()
            .Where(source =>
                source.Name.Contains("brother_frank") ||
                source.DisplayName.Contains("Brother Frank") ||
                source.DisplayName.Contains("Ewald Frank"))
            .Select(source => new
            {
                source.Id,
                source.DisplayName,
                source.SourceType,
                source.LocalFolderPath
            })
            .ToListAsync();

        if (sourceRows.Count == 0)
        {
            return false;
        }

        var author = await dbContext.Authors
            .AsNoTracking()
            .Where(item => item.FullName == "Ewald Frank" || item.DisplayName == "Brother Frank")
            .Select(item => new { item.Id, item.FullName, item.DisplayName })
            .FirstOrDefaultAsync();
        if (author is null ||
            !string.Equals(author.FullName, "Ewald Frank", StringComparison.Ordinal) ||
            !string.Equals(author.DisplayName, "Brother Frank", StringComparison.Ordinal))
        {
            return true;
        }

        var sourceIds = sourceRows.Select(source => source.Id).ToList();
        foreach (var source in sourceRows)
        {
            if (!string.Equals(source.DisplayName, "Brother Frank Publications", StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(source.SourceType) ||
                string.Equals(source.SourceType, "SermonPdfCollection", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(source.SourceType, "Brother Frank", StringComparison.OrdinalIgnoreCase) ||
                source.LocalFolderPath?.Contains(
                    Path.Combine("custom-library", "sermons"),
                    StringComparison.OrdinalIgnoreCase) == true ||
                (string.IsNullOrWhiteSpace(source.LocalFolderPath) && Directory.Exists(publicationFolder)))
            {
                return true;
            }
        }

        return await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.ContentSourceId != null && sourceIds.Contains(sermon.ContentSourceId.Value))
            .AnyAsync(sermon =>
                sermon.AuthorId != author.Id ||
                sermon.Title == "Ewald Frank - Revelation - english" ||
                sermon.Title == "Ewald Frank Revelation english" ||
                sermon.SermonCode == "BROTHER-FRANK" ||
                string.IsNullOrWhiteSpace(sermon.Title));
    }

    private static async Task EnsureBrotherFrankPublicationMetadataAsync(MessageFlowDbContext dbContext)
    {
        var sources = await dbContext.ContentSources
            .Where(source =>
                source.Name.Contains("brother_frank") ||
                source.DisplayName.Contains("Brother Frank") ||
                source.DisplayName.Contains("Ewald Frank"))
            .ToListAsync();

        if (sources.Count == 0)
        {
            return;
        }

        var changed = false;
        var author = await dbContext.Authors.FirstOrDefaultAsync(item => item.FullName == "Ewald Frank") ??
                     await dbContext.Authors.FirstOrDefaultAsync(item => item.DisplayName == "Brother Frank");

        if (author is null)
        {
            author = new Author
            {
                FullName = "Ewald Frank",
                DisplayName = "Brother Frank",
                Description = "Brother Frank local custom publication library."
            };
            dbContext.Authors.Add(author);
            changed = true;
        }
        else
        {
            if (!string.Equals(author.FullName, "Ewald Frank", StringComparison.Ordinal))
            {
                author.FullName = "Ewald Frank";
                changed = true;
            }

            if (!string.Equals(author.DisplayName, "Brother Frank", StringComparison.Ordinal))
            {
                author.DisplayName = "Brother Frank";
                changed = true;
            }
        }

        var publicationFolder = Path.Combine(
            Path.GetDirectoryName(MessageFlowDatabase.DefaultDatabasePath)!,
            "custom-library",
            "publications");

        foreach (var source in sources)
        {
            if (!string.Equals(source.DisplayName, "Brother Frank Publications", StringComparison.Ordinal))
            {
                source.DisplayName = "Brother Frank Publications";
                changed = true;
            }

            var sermons = await dbContext.Sermons
                .Where(sermon => sermon.ContentSourceId == source.Id)
                .ToListAsync();
            var hasCircularLetters = false;
            var context = new SourceMetadataContext(
                source.Id,
                source.Name,
                "Brother Frank Publications",
                source.SourceType);

            foreach (var sermon in sermons)
            {
                var metadataRoot = Path.GetDirectoryName(sermon.SourceFilePath) ??
                                   source.LocalFolderPath ??
                                   publicationFolder;
                var metadata = SermonMetadataParser.Parse(sermon.SourceFilePath, metadataRoot, context);
                hasCircularLetters = hasCircularLetters || IsCircularLetterMetadata(metadata);

                if (sermon.AuthorId != author.Id)
                {
                    sermon.AuthorId = author.Id;
                    changed = true;
                }

                if (!string.Equals(sermon.Title, metadata.Title, StringComparison.Ordinal))
                {
                    sermon.Title = metadata.Title;
                    changed = true;
                }

                if (!string.Equals(sermon.SermonCode, metadata.SermonCode, StringComparison.Ordinal))
                {
                    sermon.SermonCode = metadata.SermonCode;
                    changed = true;
                }

                if (sermon.Year != metadata.Year)
                {
                    sermon.Year = metadata.Year;
                    changed = true;
                }

                if (sermon.Date != metadata.Date)
                {
                    sermon.Date = metadata.Date;
                    changed = true;
                }

                if (!string.Equals(sermon.Language, metadata.Language, StringComparison.Ordinal))
                {
                    sermon.Language = metadata.Language;
                    changed = true;
                }
            }

            var repairedSourceType = hasCircularLetters ? "CircularLetter" : "Book";
            if (!string.Equals(source.SourceType, repairedSourceType, StringComparison.OrdinalIgnoreCase))
            {
                source.SourceType = repairedSourceType;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(source.LocalFolderPath) ||
                source.LocalFolderPath.Contains(
                    Path.Combine("custom-library", "sermons"),
                    StringComparison.OrdinalIgnoreCase))
            {
                source.LocalFolderPath = publicationFolder;
                changed = true;
            }
        }

        if (!changed)
        {
            return;
        }

        Directory.CreateDirectory(publicationFolder);
        await dbContext.SaveChangesAsync();
        await MessageFlowDatabaseRepair.RebuildSearchIndexAsync(MessageFlowDatabase.DefaultDatabasePath, App.LogStartupMessage);
    }

    private async Task RefreshFilterOptionsPreservingSelectionAsync()
    {
        // Imports and repairs end here: the sermon finder reads the library again on next use.
        SermonCatalog.Invalidate();
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        await LoadFilterOptionsAsync(dbContext, SelectedAuthor?.Value, SelectedSourceFilter?.Value, SelectedYear?.Value);
    }

    private async Task LoadBibleTranslationsAsync(int? preferredTranslationId = null)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var bibleLanguage = SelectedContentLanguage.BibleLanguageName;
        var translations = await dbContext.BibleTranslations
            .AsNoTracking()
            .Where(translation => translation.Language == bibleLanguage)
            .OrderBy(translation => translation.Abbreviation)
            .ThenBy(translation => translation.Name)
            .Select(translation => new BibleTranslationOption(
                translation.Id,
                translation.Name,
                translation.Abbreviation,
                translation.Language))
            .ToListAsync();

        var preferredAbbreviation = SelectedContentLanguage.PreferredBibleAbbreviation;
        var existingSelectionId = preferredTranslationId ?? SelectedBibleTranslation?.Id;
        BibleTranslations.Clear();
        foreach (var translation in translations)
        {
            BibleTranslations.Add(translation);
        }

        SelectedBibleTranslation =
            BibleTranslations.FirstOrDefault(translation =>
                string.Equals(translation.Abbreviation, preferredAbbreviation, StringComparison.OrdinalIgnoreCase)) ??
            (existingSelectionId is null
                ? BibleTranslations.FirstOrDefault()
                : BibleTranslations.FirstOrDefault(translation => translation.Id == existingSelectionId.Value) ??
                  BibleTranslations.FirstOrDefault());

        currentBibleVerseCount = SelectedBibleTranslation is null
            ? 0
            : await dbContext.BibleVerses
                .AsNoTracking()
                .CountAsync(verse => verse.TranslationId == SelectedBibleTranslation.Id);
        OnPropertyChanged(nameof(CurrentBibleVerseCountDisplay));

        IsBibleAvailable = BibleTranslations.Count > 0;
        if (!IsBibleAvailable)
        {
            BibleResults.Clear();
            BibleNavigationItems.Clear();
            SelectedBibleNavigationItem = null;
            SelectedBibleVerse = null;
        }

        App.LogStartupMessage(
            $"Loaded Bible translations for {bibleLanguage}: {BibleTranslations.Count} " +
            $"[{string.Join(", ", BibleTranslations.Select(translation => translation.Abbreviation))}]; " +
            $"selected={SelectedBibleTranslation?.Abbreviation ?? "(none)"}.");
    }

    private async Task LoadContentSourcesAsync(int? preferredSourceId = null)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var sources = await dbContext.ContentSources
            .AsNoTracking()
            .OrderBy(source => source.DisplayName)
            .ThenBy(source => source.Name)
            .Select(source => new ContentSourceViewModel(
                source.Id,
                source.Name,
                source.DisplayName,
                source.SourceType,
                source.Description,
                source.LocalFolderPath))
            .ToListAsync();

        ContentSources.Clear();
        foreach (var source in sources)
        {
            ContentSources.Add(source);
        }

        RefreshManageableContentSources();

        var visibleSources = ManageableContentSources.Count > 0
            ? ManageableContentSources
            : ContentSources;

        SelectedContentSource = preferredSourceId is null
            ? visibleSources.FirstOrDefault(source => source.Id == SelectedContentSource?.Id) ??
              visibleSources.FirstOrDefault()
            : visibleSources.FirstOrDefault(source => source.Id == preferredSourceId.Value) ??
              visibleSources.FirstOrDefault();

        if (sources.Count == 0)
        {
            SelectedSourceDetails = SourceDiagnosticsViewModel.None;
            StatusText = Loc.T("Msg_NoContentSources");
            return;
        }

        _ = LoadSelectedSourceDiagnosticsAsync(SelectedContentSource);
    }

    private void RefreshManageableContentSources()
    {
        var selectedSourceId = SelectedContentSource?.Id;

        ManageableContentSources.Clear();
        foreach (var source in ContentSources.Where(source =>
                     (ShowTestSourcesInManageSources || !LooksLikeTestSource(source)) &&
                     !IsDeferredFrankLibrary(source)))
        {
            ManageableContentSources.Add(source);
        }

        if (SelectedContentSource is not null &&
            ((!ShowTestSourcesInManageSources && LooksLikeTestSource(SelectedContentSource)) ||
             IsDeferredFrankLibrary(SelectedContentSource)))
        {
            SelectedContentSource = ManageableContentSources.FirstOrDefault();
            return;
        }

        if (SelectedContentSource is null && ManageableContentSources.Count > 0)
        {
            SelectedContentSource = selectedSourceId is null
                ? ManageableContentSources.FirstOrDefault()
                : ManageableContentSources.FirstOrDefault(source => source.Id == selectedSourceId.Value) ??
                  ManageableContentSources.FirstOrDefault();
        }
    }

    public void RefreshProjectionDisplayOptions()
    {
        var savedPreference = ProjectionDisplayService.LoadPreference();
        var currentPreference = SelectedProjectionDisplayOption?.PreferenceKey;
        var preferredKey = string.IsNullOrWhiteSpace(currentPreference)
            ? savedPreference
            : currentPreference;

        var options = ProjectionDisplayService.GetDisplayOptions();
        ProjectionDisplayOptions.Clear();
        foreach (var option in options)
        {
            ProjectionDisplayOptions.Add(option);
        }

        var selectedOption = ProjectionDisplayOptions.FirstOrDefault(option =>
                                 string.Equals(option.PreferenceKey, preferredKey, StringComparison.OrdinalIgnoreCase)) ??
                             ProjectionDisplayOptions.FirstOrDefault(option => option.IsAuto) ??
                             ProjectionDisplayOptions.FirstOrDefault();

        suppressProjectionDisplayPreferenceSave = true;
        try
        {
            SelectedProjectionDisplayOption = selectedOption;
        }
        finally
        {
            suppressProjectionDisplayPreferenceSave = false;
        }
    }

    private void RequestProjectionDisplayTest()
    {
        ProjectionTestRequested?.Invoke();
    }

    private void RequestProjectionPreview()
    {
        ProjectionPreviewRequested?.Invoke();
    }

    // A- / A+ / Auto never touch the slide on the projector (the congregation saw the text change
    // size during the service): they set the size of the next slide.
    private void DecreaseProjectionTextSize() => AskForNextSlide(NextProjectionFontScaleStep - 1);

    private void IncreaseProjectionTextSize() => AskForNextSlide(NextProjectionFontScaleStep + 1);

    private void ResetProjectionTextSize() => AskForNextSlide(0);

    private void AskForNextSlide(int step)
    {
        nextProjectionFontScaleStep = Math.Clamp(step, MinProjectionFontScaleStep, MaxProjectionFontScaleStep);
        RaiseProjectionTextSizeProperties();
        StatusText = IsProjectionFontAuto
            ? Loc.T("Msg_NextSlideAutoSize")
            : Loc.F("Msg_NextSlideSize", Math.Round(NextProjectionFontScaleMultiplier * 100));
    }

    private void RaiseProjectionTextSizeProperties()
    {
        OnPropertyChanged(nameof(ProjectionFontScaleStep));
        OnPropertyChanged(nameof(ProjectionFontScaleMultiplier));
        OnPropertyChanged(nameof(NextProjectionFontScaleStep));
        OnPropertyChanged(nameof(NextProjectionFontScaleMultiplier));
        OnPropertyChanged(nameof(IsProjectionFontAuto));
        RaiseProjectionTextSizeCommandStates();
    }

    private void RequestPreviousProjectionPage()
    {
        PreviousProjectionPageRequested?.Invoke();
    }

    private void RequestNextProjectionPage()
    {
        NextProjectionPageRequested?.Invoke();
    }

    private async Task LoadSelectedSourceDiagnosticsAsync(ContentSourceViewModel? source)
    {
        var version = Interlocked.Increment(ref sourceDetailsRequestVersion);
        if (source is null)
        {
            SelectedSourceDetails = SourceDiagnosticsViewModel.None;
            return;
        }

        SelectedSourceDetails = SourceDiagnosticsViewModel.Loading(source);

        try
        {
            var details = await BuildSourceDiagnosticsAsync(source);
            if (version == Volatile.Read(ref sourceDetailsRequestVersion))
            {
                SelectedSourceDetails = details;
            }
        }
        catch (Exception ex)
        {
            if (version == Volatile.Read(ref sourceDetailsRequestVersion))
            {
                SelectedSourceDetails = new SourceDiagnosticsViewModel(
                    source.DisplayName,
                    source.SourceTypeDisplay,
                    string.IsNullOrWhiteSpace(source.LocalFolderPath) ? "No local folder configured." : source.LocalFolderPath,
                    "Diagnostics Failed",
                    0,
                    0,
                    0,
                    "Could not load author details.",
                    LooksLikeTestSource(source),
                    1,
                    [$"Diagnostics failed: {ex.Message}"]);
            }
        }
    }

    private async Task<SourceDiagnosticsViewModel> BuildSourceDiagnosticsAsync(ContentSourceViewModel source)
    {
        var sourceContext = CreateSourceMetadataContext(source);
        var looksLikeTestSource = LooksLikeTestSource(source);
        var localFolderPath = string.IsNullOrWhiteSpace(source.LocalFolderPath)
            ? null
            : Path.GetFullPath(source.LocalFolderPath);
        var folderMissing = string.IsNullOrWhiteSpace(localFolderPath) || !Directory.Exists(localFolderPath);
        var scan = folderMissing
            ? new PdfSourceScanResult(
                new List<string>(),
                string.IsNullOrWhiteSpace(localFolderPath)
                    ? new List<string> { "No local folder configured." }
                    : new List<string> { $"Missing folder: {localFolderPath}" })
            : await Task.Run(() => ScanPdfFiles(localFolderPath!));

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();

        var documentRows = await dbContext.Sermons
            .AsNoTracking()
            .Where(sermon => sermon.ContentSourceId == source.Id)
            .Select(sermon => new SourceDocumentDiagnosticsRow(
                sermon.Title,
                sermon.SermonCode,
                sermon.Year,
                sermon.Date,
                sermon.Location,
                sermon.Language,
                sermon.AuthorId,
                sermon.Author == null
                    ? string.Empty
                    : string.IsNullOrWhiteSpace(sermon.Author.DisplayName)
                        ? sermon.Author.FullName
                        : sermon.Author.DisplayName,
                sermon.SourceFilePath))
            .ToListAsync();

        var paragraphCount = await dbContext.SermonParagraphs
            .AsNoTracking()
            .Where(paragraph => paragraph.Sermon!.ContentSourceId == source.Id)
            .CountAsync();

        var linkedAuthors = documentRows
            .Select(row => row.AuthorDisplayName)
            .Where(author => !string.IsNullOrWhiteSpace(author))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(author => author)
            .ToList();
        var linkedAuthorDisplay = linkedAuthors.Count == 0
            ? "No imported author available."
            : string.Join(", ", linkedAuthors);

        var suspiciousMetadata = FindSuspiciousMetadata(source, sourceContext, documentRows);
        var status = DetermineSourceStatus(
            source,
            sourceContext,
            folderMissing,
            scan.PdfFilePaths.Count,
            looksLikeTestSource,
            suspiciousMetadata.Count);

        return new SourceDiagnosticsViewModel(
            source.DisplayName,
            source.SourceTypeDisplay,
            string.IsNullOrWhiteSpace(localFolderPath) ? "No local folder configured." : localFolderPath,
            status,
            documentRows.Count,
            paragraphCount,
            scan.PdfFilePaths.Count,
            linkedAuthorDisplay,
            looksLikeTestSource,
            suspiciousMetadata.Count,
            suspiciousMetadata.Samples);
    }

    private static SuspiciousMetadataResult FindSuspiciousMetadata(
        ContentSourceViewModel source,
        SourceMetadataContext sourceContext,
        IReadOnlyList<SourceDocumentDiagnosticsRow> documentRows)
    {
        var sourceRoot = string.IsNullOrWhiteSpace(source.LocalFolderPath)
            ? null
            : Path.GetFullPath(source.LocalFolderPath);
        var suspiciousCount = 0;
        var samples = new List<string>();

        foreach (var row in documentRows)
        {
            var reason = GetSuspiciousMetadataReason(row, sourceContext, sourceRoot);
            if (string.IsNullOrWhiteSpace(reason))
            {
                continue;
            }

            suspiciousCount++;
            if (samples.Count < 5)
            {
                samples.Add(reason);
            }
        }

        return new SuspiciousMetadataResult(suspiciousCount, samples);
    }

    private static string GetSuspiciousMetadataReason(
        SourceDocumentDiagnosticsRow row,
        SourceMetadataContext sourceContext,
        string? sourceRoot)
    {
        var fileName = Path.GetFileName(row.SourceFilePath);

        if (string.IsNullOrWhiteSpace(row.Title))
        {
            return $"{fileName}: title is empty.";
        }

        if (string.Equals(row.Title.Trim(), "en RB", StringComparison.OrdinalIgnoreCase))
        {
            return $"{fileName}: title is still \"en RB\".";
        }

        if (row.Title.Trim().Length < 4)
        {
            return $"{fileName}: title is shorter than 4 characters.";
        }

        var metadataRoot = sourceRoot ??
                           Path.GetDirectoryName(row.SourceFilePath) ??
                           Directory.GetCurrentDirectory();
        SermonMetadata expectedMetadata;
        try
        {
            expectedMetadata = SermonMetadataParser.Parse(row.SourceFilePath, metadataRoot, sourceContext);
        }
        catch (Exception ex)
        {
            return $"{fileName}: metadata parser failed ({ex.Message}).";
        }

        if (expectedMetadata.Year > 0 && row.Year != expectedMetadata.Year)
        {
            return $"{fileName}: year is {row.Year}, expected {expectedMetadata.Year}.";
        }

        if (IsCircularLetterMetadata(expectedMetadata) &&
            !row.Title.StartsWith("Circular Letter", StringComparison.OrdinalIgnoreCase))
        {
            return $"{fileName}: circular-letter filename has non-circular title \"{row.Title}\".";
        }

        return string.Empty;
    }

    private static string DetermineSourceStatus(
        ContentSourceViewModel source,
        SourceMetadataContext sourceContext,
        bool folderMissing,
        int pdfFilesFound,
        bool looksLikeTestSource,
        int suspiciousMetadataCount)
    {
        if (looksLikeTestSource)
        {
            return "Test Source";
        }

        if (folderMissing)
        {
            return "Folder Missing";
        }

        if (pdfFilesFound == 0)
        {
            return "No PDFs Found";
        }

        if (suspiciousMetadataCount > 0)
        {
            return "Needs Metadata Repair";
        }

        if (SermonMetadataParser.IsEwaldFrankSource(sourceContext) &&
            string.Equals(source.SourceType, "CircularLetter", StringComparison.OrdinalIgnoreCase))
        {
            return "Production Ready";
        }

        return "Production Ready";
    }

    private async Task LoadProjectionHistoryAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
        var language = ContentLanguageCode;

        var historyItems = await dbContext.ProjectionHistories
            .AsNoTracking()
            .Where(history => history.SermonParagraph != null &&
                              history.SermonParagraph.Sermon != null &&
                              history.SermonParagraph.Sermon.Language == language)
            .OrderByDescending(history => history.ProjectedAt)
            .ThenByDescending(history => history.Id)
            .Take(75)
            .Select(history => new
            {
                history.Id,
                history.ProjectedAt,
                ParagraphId = history.SermonParagraphId,
                history.SermonParagraph!.ParagraphNumber,
                Text = history.SermonParagraph.Text,
                SermonTitle = history.SermonParagraph.Sermon!.Title,
                history.SermonParagraph.Sermon.SermonCode,
                history.SermonParagraph.Sermon.Year,
                SourceName = history.SermonParagraph.Sermon.ContentSource != null
                    ? history.SermonParagraph.Sermon.ContentSource.Name
                    : null,
                SourceDisplayName = history.SermonParagraph.Sermon.ContentSource != null
                    ? history.SermonParagraph.Sermon.ContentSource.DisplayName
                    : null,
                AuthorDisplayName = history.SermonParagraph.Sermon.Author != null
                    ? history.SermonParagraph.Sermon.Author.DisplayName
                    : null,
                AuthorFullName = history.SermonParagraph.Sermon.Author != null
                    ? history.SermonParagraph.Sermon.Author.FullName
                    : null
            })
            .ToListAsync();

        ProjectionHistoryItems.Clear();
        foreach (var history in historyItems.Where(history =>
                     !IsHiddenFromChurchUi(history.SourceName, history.SourceDisplayName) &&
                     !IsDeferredFrankLibrary(history.AuthorFullName, history.AuthorDisplayName)))
        {
            ProjectionHistoryItems.Add(new SavedParagraphViewModel(
                history.Id,
                history.ParagraphId,
                history.SermonTitle,
                history.SermonCode,
                history.Year,
                history.ParagraphNumber,
                CreatePreview(history.Text),
                history.ProjectedAt,
                Loc.T("Fav_KindHistory")));
        }

        OnPropertyChanged(nameof(IsProjectionHistoryEmpty));
    }

    private async Task RefreshSelectedFavoriteStateAsync(int? paragraphId)
    {
        if (paragraphId is null || SelectedParagraph is null || SelectedParagraph.ParagraphId != paragraphId.Value)
        {
            OnPropertyChanged(nameof(FavoriteButtonText));
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            SelectedParagraph.IsFavorite = await dbContext.FavoriteParagraphs
                .AsNoTracking()
                .AnyAsync(favorite => favorite.SermonParagraphId == paragraphId.Value);

            OnPropertyChanged(nameof(FavoriteButtonText));
        }
        catch
        {
            OnPropertyChanged(nameof(FavoriteButtonText));
        }
    }

    private async Task RefreshSelectedBibleFavoriteStateAsync(int? verseId)
    {
        if (verseId is null || SelectedBibleVerse is null || SelectedBibleVerse.VerseId != verseId.Value)
        {
            selectedBibleVerseIsFavorite = false;
            OnPropertyChanged(nameof(FavoriteButtonText));
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var isFavorite = await dbContext.BibleFavoriteVerses
                .AsNoTracking()
                .AnyAsync(favorite => favorite.BibleVerseId == verseId.Value);

            if (SelectedBibleVerse?.VerseId != verseId.Value)
            {
                return;
            }

            selectedBibleVerseIsFavorite = isFavorite;
            OnPropertyChanged(nameof(FavoriteButtonText));
        }
        catch (Exception ex)
        {
            App.LogStartupError("Bible favorite state refresh failed.", ex);
            OnPropertyChanged(nameof(FavoriteButtonText));
        }
    }

    private async Task RecordProjectionHistoryAsync(
        ParagraphResultViewModel paragraph,
        string searchQuery)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            dbContext.ProjectionHistories.Add(new ProjectionHistory
            {
                SermonParagraphId = paragraph.ParagraphId,
                ProjectedAt = DateTime.UtcNow,
                SearchQuery = TrimTo(searchQuery.Trim(), 500)
            });

            await dbContext.SaveChangesAsync();
            await LoadProjectionHistoryAsync();
            StatusText = Loc.T("Msg_SavedProjectionHistory");
        }
        catch (Exception ex)
        {
            StatusText = Loc.F("Msg_ProjectionHistoryUpdateFailed", ex.Message);
        }
    }

    private void UpdateImportProgress(ImportProgress progress)
    {
        var position = progress.TotalFiles > 0 && progress.CurrentFile > 0
            ? Loc.F("Msg_ImportFileOf", progress.CurrentFile, progress.TotalFiles)
            : string.Empty;

        StatusText = Loc.F(
            "Msg_ImportProgress",
            position,
            progress.Message,
            progress.ImportedParagraphs,
            progress.SkippedFiles,
            progress.ErrorCount);
    }

    private static string CreateSourceName(string displayName)
    {
        var builder = new StringBuilder(displayName.Length);
        var previousWasSeparator = false;

        foreach (var character in displayName.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                previousWasSeparator = false;
                continue;
            }

            if (previousWasSeparator)
            {
                continue;
            }

            builder.Append('_');
            previousWasSeparator = true;
        }

        var name = builder.ToString().Trim('_');
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "source";
        }

        return TrimTo(name, 120);
    }

    private static string CreatePreview(string text)
    {
        return ParagraphDisplayTextCleaner.CreatePreview(text);
    }

    private static string FormatCount(int count, string singular, string plural)
    {
        return count == 1 ? $"1 {singular}" : $"{count:N0} {plural}";
    }

    private string GetSearchResultsPanelTitle()
    {
        // Titled from the documents actually on screen, not from the selected library's declared
        // type. One library holds circular letters, meetings and books, so the library's type
        // would call a book "Circular Letter Results".
        var resultContentTypes = allParagraphResults
            .Select(result => result.EffectiveContentType)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return GetSearchResultsPanelTitleForSourceTypes(resultContentTypes);
    }

    private static string GetSearchResultsPanelTitleForSourceTypes(IReadOnlyCollection<string> sourceTypes)
    {
        if (sourceTypes.Count == 1)
        {
            var sourceType = sourceTypes.First();
            if (string.Equals(sourceType, "CircularLetter", StringComparison.OrdinalIgnoreCase))
            {
                return Loc.T("Panel_CircularLetterResults");
            }

            if (string.Equals(sourceType, "SermonPdfCollection", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sourceType, "Sermon", StringComparison.OrdinalIgnoreCase))
            {
                return Loc.T("Panel_SermonResults");
            }
        }

        return Loc.T("Panel_SearchResults");
    }

    private static string TrimTo(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private static string NormalizeFilePathForComparison(string filePath)
    {
        return Path.GetFullPath(filePath).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
    }

    private static bool CanImportPdfSourceType(string sourceType)
    {
        return string.Equals(sourceType, "SermonPdfCollection", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(sourceType, "CircularLetter", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeTestSource(ContentSourceViewModel source)
    {
        return LooksLikeTestSource(source.Name, source.DisplayName, source.LocalFolderPath);
    }

    private static bool LooksLikeTestSource(string name, string displayName, string? localFolderPath)
    {
        return displayName.Contains("Test", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("test", StringComparison.OrdinalIgnoreCase) ||
               (!string.IsNullOrWhiteSpace(localFolderPath) &&
                localFolderPath.Contains("Ewald Frank Test", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsDeferredFrankLibrary(ContentSourceViewModel source)
    {
        return IsDeferredFrankLibrary(source.Name, source.DisplayName, source.LocalFolderPath);
    }

    private static bool IsHiddenFromChurchUi(string? name, string? displayName, string? path = null)
    {
        return LooksLikeTestSource(name ?? string.Empty, displayName ?? string.Empty, path) ||
               IsDeferredFrankLibrary(name, displayName, path);
    }

    private static bool IsDeferredFrankLibrary(string? name, string? displayName, string? path = null)
    {
        if (ShowBrotherFrankLibrary)
        {
            return false;
        }

        return ContainsFrankLibraryMarker(name) ||
               ContainsFrankLibraryMarker(displayName) ||
               ContainsFrankLibraryMarker(path);
    }

    private static bool ContainsFrankLibraryMarker(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.Contains("brother_frank", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("ewald_frank", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("Ewald Frank", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("Brother Frank", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCircularLetterMetadata(SermonMetadata metadata)
    {
        return metadata.Title.StartsWith("Circular Letter", StringComparison.OrdinalIgnoreCase) ||
               metadata.SermonCode.StartsWith("CL-", StringComparison.OrdinalIgnoreCase);
    }

    private static bool WouldRepairSourceMetadata(
        SourceDocumentDiagnosticsRow sermon,
        SermonMetadata metadata,
        int? expectedAuthorId)
    {
        return !string.Equals(sermon.Title, metadata.Title, StringComparison.Ordinal) ||
               !string.Equals(sermon.SermonCode, metadata.SermonCode, StringComparison.Ordinal) ||
               sermon.Year != metadata.Year ||
               sermon.Date != metadata.Date ||
               !string.Equals(sermon.Location, metadata.Location, StringComparison.Ordinal) ||
               !string.Equals(sermon.Language, metadata.Language, StringComparison.Ordinal) ||
               expectedAuthorId is null ||
               sermon.AuthorId != expectedAuthorId.Value;
    }

    private static SourceMetadataContext CreateSourceMetadataContext(ContentSourceViewModel source)
    {
        return new SourceMetadataContext(
            source.Id,
            source.Name,
            source.DisplayName,
            source.SourceType);
    }

    private static async Task<int> EnsureSourceRepairAuthorAsync(
        MessageFlowDbContext dbContext,
        SourceMetadataContext sourceContext)
    {
        var authorMetadata = SermonMetadataParser.GetAuthorMetadata(sourceContext);
        var existingAuthor = await dbContext.Authors
            .FirstOrDefaultAsync(author => author.FullName == authorMetadata.FullName) ??
                             await dbContext.Authors.FirstOrDefaultAsync(
                                 author => author.DisplayName == authorMetadata.DisplayName);

        if (existingAuthor is not null)
        {
            var changed = false;
            if (!string.Equals(existingAuthor.FullName, authorMetadata.FullName, StringComparison.Ordinal))
            {
                existingAuthor.FullName = TrimTo(authorMetadata.FullName, 200);
                changed = true;
            }

            if (!string.Equals(existingAuthor.DisplayName, authorMetadata.DisplayName, StringComparison.Ordinal))
            {
                existingAuthor.DisplayName = TrimTo(authorMetadata.DisplayName, 120);
                changed = true;
            }

            if (!string.Equals(existingAuthor.Description, authorMetadata.Description, StringComparison.Ordinal))
            {
                existingAuthor.Description = TrimTo(authorMetadata.Description, 1000);
                changed = true;
            }

            if (changed)
            {
                await dbContext.SaveChangesAsync();
            }

            return existingAuthor.Id;
        }

        var author = new Author
        {
            FullName = TrimTo(authorMetadata.FullName, 200),
            DisplayName = TrimTo(authorMetadata.DisplayName, 120),
            Description = TrimTo(authorMetadata.Description, 1000)
        };

        dbContext.Authors.Add(author);
        await dbContext.SaveChangesAsync();

        return author.Id;
    }

    private static void BackupDatabaseFile(string databasePath, string backupPath)
    {
        if (!File.Exists(databasePath))
        {
            throw new FileNotFoundException("The MessageFlow database could not be found.", databasePath);
        }

        var backupDirectory = Path.GetDirectoryName(backupPath);
        if (!string.IsNullOrWhiteSpace(backupDirectory))
        {
            Directory.CreateDirectory(backupDirectory);
        }

        if (File.Exists(backupPath))
        {
            File.Delete(backupPath);
        }

        SqliteConnection.ClearAllPools();

        var sourceConnectionString = MessageFlowDatabase.CreateConnectionString(databasePath);

        var destinationConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = backupPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        using var source = new SqliteConnection(sourceConnectionString);
        using var destination = new SqliteConnection(destinationConnectionString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static void RestoreDatabaseFile(string databasePath, string selectedBackupPath)
    {
        if (!File.Exists(selectedBackupPath))
        {
            throw new FileNotFoundException("The selected backup file could not be found.", selectedBackupPath);
        }

        MessageFlowDatabase.EnsureDatabaseDirectory(databasePath);
        if (string.Equals(
                Path.GetFullPath(databasePath),
                Path.GetFullPath(selectedBackupPath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Select a backup file other than the current MessageFlow database.");
        }

        var safetyBackupPath = CreateSafetyBackupPath(databasePath);
        BackupDatabaseFile(databasePath, safetyBackupPath);

        SqliteConnection.ClearAllPools();

        File.Copy(selectedBackupPath, databasePath, overwrite: true);
        DeleteIfExists($"{databasePath}-wal");
        DeleteIfExists($"{databasePath}-shm");

        SqliteConnection.ClearAllPools();
    }

    private static string CreateSafetyBackupPath(string databasePath)
    {
        var databaseDirectory = Path.GetDirectoryName(databasePath) ?? Directory.GetCurrentDirectory();
        var backupDirectory = Path.Combine(databaseDirectory, "backups");
        Directory.CreateDirectory(backupDirectory);
        return Path.Combine(
            backupDirectory,
            $"messageflow_safety_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}.db");
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// The folder every backup is written to, beside the database. Resolved the same way as
    /// the backup writers above, so the button opens exactly where they save.
    /// </summary>
    /// <summary>The folder chosen for the backup of this session, when it is still there.</summary>
    private string? LatestBackupFolder() =>
        File.Exists(LatestBackupPath) ? Path.GetDirectoryName(LatestBackupPath) : null;

    /// <summary>Backups and restores start in the usual folder; a read-only disk must not block them.</summary>
    private static string EnsureBackupsFolder()
    {
        var folder = ResolveBackupsFolder();
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            App.LogStartupError("The backup folder could not be created.", ex);
        }

        return folder;
    }

    private static string ResolveBackupsFolder()
    {
        var databasePath = MessageFlowDatabase.DefaultDatabasePath;
        return Path.Combine(
            Path.GetDirectoryName(databasePath) ?? Directory.GetCurrentDirectory(),
            "backups");
    }

    private bool CanOpenLatestBackupFolder()
    {
        // Gated on what is actually on disk, not on LatestBackupPath. That property only holds a
        // backup made during this session, so keying off it left the button greyed out on every
        // fresh launch even when the folder held backups from previous ones.
        if (IsDatabaseOperationRunning)
        {
            return false;
        }

        try
        {
            var backupFolder = ResolveBackupsFolder();
            return LatestBackupFolder() is not null ||
                   (Directory.Exists(backupFolder) && Directory.EnumerateFiles(backupFolder).Any());
        }
        catch (Exception)
        {
            // An unreadable or disconnected backup location simply means there is nothing to open.
            return false;
        }
    }

    private static string CreateAuthorLabel(string displayName, string fullName, int authorId)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        if (!string.IsNullOrWhiteSpace(fullName))
        {
            return fullName;
        }

        return CreateMissingAuthorLabel(authorId);
    }

    private static string CreateMissingAuthorLabel(int authorId)
    {
        return authorId == 1 ? Loc.T("Author_Branham") : (authorId == 2 ? Loc.T("Author_Frank") : Loc.F("Msg_AuthorNumber", authorId));
    }

    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    private void ClearSelectedSong()
    {
        var changed = false;

        if (selectedSong is not null)
        {
            selectedSong = null;
            OnPropertyChanged(nameof(SelectedSong));
            changed = true;
        }

        if (selectedSongSection is not null)
        {
            selectedSongSection = null;
            OnPropertyChanged(nameof(SelectedSongSection));
            changed = true;
        }

        if (changed)
        {
            RaiseCurrentSelectionProperties();
        }
    }

    private void ClearNonSongSelection()
    {
        if (selectedParagraph is not null && !isSermonReadingMode)
        {
            selectedParagraph = null;
            OnPropertyChanged(nameof(SelectedParagraph));
        }

        if (selectedBibleVerse is not null)
        {
            selectedBibleVerse = null;
            selectedBibleVerseIsFavorite = false;
            OnPropertyChanged(nameof(SelectedBibleVerse));
        }

        if (selectedBibleNavigationItem is not null)
        {
            selectedBibleNavigationItem = null;
            OnPropertyChanged(nameof(SelectedBibleNavigationItem));
        }
    }

    private void RaiseCurrentSelectionProperties()
    {
        OnPropertyChanged(nameof(SelectedParagraphHeader));
        OnPropertyChanged(nameof(SelectedParagraphMeta));
        OnPropertyChanged(nameof(PreviewHeader));
        OnPropertyChanged(nameof(PreviewMeta));
        OnPropertyChanged(nameof(PreviewText));
        OnPropertyChanged(nameof(NextParagraphPreview));
        OnPropertyChanged(nameof(ProjectionParagraphTitle));
        OnPropertyChanged(nameof(ProjectionParagraphNumber));
        OnPropertyChanged(nameof(SelectedParagraphText));
        OnPropertyChanged(nameof(HasProjectionPages));
        OnPropertyChanged(nameof(ProjectionPageIndicatorText));
        RaiseProjectionPageCommandStates();
    }

    private bool CanUseCurrentSelection()
    {
        return IsBibleMode
            ? SelectedBibleVerse is not null
            : IsSongsMode
                ? SelectedSongSection is not null
                : SelectedParagraph is not null;
    }

    private bool CanNavigateCurrentSelection()
    {
        if (IsBibleMode)
        {
            return SelectedBibleVerse is not null;
        }

        if (IsSongsMode)
        {
            return SelectedSongSection is not null;
        }

        return IsSermonReadingMode && SelectedParagraph is not null;
    }

    private bool CanNavigatePreviousCurrentSelection()
    {
        if (!CanNavigateCurrentSelection())
        {
            return false;
        }

        if (IsBibleMode)
        {
            return SelectedBibleVerse is not null;
        }

        if (IsSongsMode)
        {
            return SelectedSongSection is not null && SongSections.IndexOf(SelectedSongSection) > 0;
        }

        return SelectedParagraph is not null &&
               focusedSermonParagraphs.FindIndex(paragraph => paragraph.ParagraphId == SelectedParagraph.ParagraphId) > 0;
    }

    private bool CanNavigateNextCurrentSelection()
    {
        if (!CanNavigateCurrentSelection())
        {
            return false;
        }

        if (IsBibleMode)
        {
            return SelectedBibleVerse is not null;
        }

        if (IsSongsMode)
        {
            var currentIndex = SelectedSongSection is null ? -1 : SongSections.IndexOf(SelectedSongSection);
            return currentIndex >= 0 && currentIndex < SongSections.Count - 1;
        }

        if (SelectedParagraph is null)
        {
            return false;
        }

        var paragraphIndex = focusedSermonParagraphs.FindIndex(
            paragraph => paragraph.ParagraphId == SelectedParagraph.ParagraphId);
        return paragraphIndex >= 0 && paragraphIndex < focusedSermonParagraphs.Count - 1;
    }

    private bool CurrentSelectionMatchesActiveProjection()
    {
        return ActiveProjectionContent?.ContentType switch
        {
            ProjectionContentType.Sermon => IsSermonMode &&
                                            SelectedParagraph is not null &&
                                            ActiveProjectionContent.SourceId == SelectedParagraph.SermonId &&
                                            ActiveProjectionContent.ItemId == SelectedParagraph.ParagraphId,
            ProjectionContentType.Bible => IsBibleMode &&
                                           SelectedBibleVerse is not null &&
                                           ActiveProjectionContent.SourceId == SelectedBibleVerse.TranslationId &&
                                           ActiveProjectionContent.ItemId == SelectedBibleVerse.VerseId,
            ProjectionContentType.Song => IsSongsMode &&
                                          SelectedSong is not null &&
                                          SelectedSongSection is not null &&
                                          ActiveProjectionContent.SourceId == SelectedSong.SongId &&
                                          ActiveProjectionContent.ItemId == SelectedSongSection.SectionId,
            _ => false
        };
    }

    private void RaiseCommandStates()
    {
        EditChurchSongCommand.RaiseCanExecuteChanged();
        // Back stayed grey in an open sermon after a visit to the Bible or the songs.
        OpenSermonCommand.RaiseCanExecuteChanged();
        BackToSermonSearchResultsCommand.RaiseCanExecuteChanged();
        PreviousParagraphCommand.RaiseCanExecuteChanged();
        NextParagraphCommand.RaiseCanExecuteChanged();
        CopyCommand.RaiseCanExecuteChanged();
        ProjectCommand.RaiseCanExecuteChanged();
        ToggleFavoriteCommand.RaiseCanExecuteChanged();
        BibleSearchCommand.RaiseCanExecuteChanged();
        BackupDatabaseCommand.RaiseCanExecuteChanged();
        RestoreDatabaseCommand.RaiseCanExecuteChanged();
        OpenBackupFolderCommand.RaiseCanExecuteChanged();
        AddNewSourceCommand.RaiseCanExecuteChanged();
        ManageSourcesCommand.RaiseCanExecuteChanged();
        ImportSourceCommand.RaiseCanExecuteChanged();
        RepairSourceMetadataCommand.RaiseCanExecuteChanged();
        RebuildSermonSearchIndexCommand.RaiseCanExecuteChanged();
        ImportBibleCommand.RaiseCanExecuteChanged();
        ClearHistoryCommand.RaiseCanExecuteChanged();
        VerifyProductionDataCommand.RaiseCanExecuteChanged();
        CleanupTestDataCommand.RaiseCanExecuteChanged();
        CleanupBrotherFrankCircularLettersCommand.RaiseCanExecuteChanged();
        TestProjectionDisplayCommand.RaiseCanExecuteChanged();
        OpenProjectionPreviewCommand.RaiseCanExecuteChanged();
        ProjectFavoriteCommand.RaiseCanExecuteChanged();
        RemoveFavoriteCommand.RaiseCanExecuteChanged();
        ProjectBibleFavoriteCommand.RaiseCanExecuteChanged();
        CopyBibleFavoriteCommand.RaiseCanExecuteChanged();
        RemoveBibleFavoriteCommand.RaiseCanExecuteChanged();
        ProjectHistoryCommand.RaiseCanExecuteChanged();
        RaiseProjectionTextSizeCommandStates();
    }

    private void RaiseProjectionTextSizeCommandStates()
    {
        DecreaseProjectionTextSizeCommand.RaiseCanExecuteChanged();
        IncreaseProjectionTextSizeCommand.RaiseCanExecuteChanged();
        ResetProjectionTextSizeCommand.RaiseCanExecuteChanged();
        RaiseProjectionPageCommandStates();
    }

    private void RaiseProjectionPageCommandStates()
    {
        PreviousProjectionPageCommand.RaiseCanExecuteChanged();
        NextProjectionPageCommand.RaiseCanExecuteChanged();
    }

    private void RaiseSermonWithinSearchCommandStates()
    {
        PreviousSermonWithinMatchCommand.RaiseCanExecuteChanged();
        NextSermonWithinMatchCommand.RaiseCanExecuteChanged();
    }

    private static async Task ApplyFavoriteStateAsync(
        MessageFlowDbContext dbContext,
        List<ParagraphResultViewModel> paragraphs,
        CancellationToken cancellationToken)
    {
        if (paragraphs.Count == 0)
        {
            return;
        }

        var paragraphIds = paragraphs.Select(paragraph => paragraph.ParagraphId).ToList();
        var favoriteIds = await dbContext.FavoriteParagraphs
            .AsNoTracking()
            .Where(favorite => paragraphIds.Contains(favorite.SermonParagraphId))
            .Select(favorite => favorite.SermonParagraphId)
            .ToListAsync(cancellationToken);
        if (favoriteIds.Count == 0)
        {
            return;
        }

        var favoriteSet = favoriteIds.ToHashSet();
        foreach (var paragraph in paragraphs)
        {
            paragraph.IsFavorite = favoriteSet.Contains(paragraph.ParagraphId);
        }
    }

    private sealed record SearchSnapshot(
        string QueryText,
        int? AuthorId,
        int? ContentSourceId,
        int? Year,
        int Version,
        bool ProjectBestResult,
        string Language,
        IReadOnlyList<int>? VisibleContentSourceIds = null,
        bool AllLanguages = false)
    {
        public bool HasFilter => AuthorId is not null || ContentSourceId is not null || Year is not null;

        public bool IsFilterOnlyBrowse => string.IsNullOrWhiteSpace(QueryText) && HasFilter;
    }

    private sealed record BibleNavigationResult(
        IReadOnlyList<BibleNavigationItemViewModel> Items,
        IReadOnlyList<BibleVerseResultViewModel> Verses,
        string StatusText,
        bool AutoPreviewFirstVerse,
        int? SelectedVerseNumber = null,
        BibleListKind Kind = BibleListKind.None);

    private sealed record PdfSourceScanResult(
        List<string> PdfFilePaths,
        List<string> InvalidOrMissingFiles);

    private sealed record SourceDocumentDiagnosticsRow(
        string Title,
        string SermonCode,
        int Year,
        DateTime? Date,
        string? Location,
        string Language,
        int AuthorId,
        string AuthorDisplayName,
        string SourceFilePath);

    private sealed record SuspiciousMetadataResult(
        int Count,
        IReadOnlyList<string> Samples);

    private sealed record SourceMetadataRepairPreview(
        int DocumentCount,
        int DocumentsToRepairCount,
        bool WouldChangeSourceType);

    private sealed record BrotherFrankCircularLetterCleanupPreview(
        int DocumentCount,
        int ParagraphCount,
        int FavoriteCount,
        int HistoryCount,
        IReadOnlyList<string> SampleTitles)
    {
        public static BrotherFrankCircularLetterCleanupPreview Empty { get; } = new(0, 0, 0, 0, []);
    }

    private readonly record struct FilterLoadResult(int LinkedAuthorCount, int LinkedSourceCount, int YearCount);
}

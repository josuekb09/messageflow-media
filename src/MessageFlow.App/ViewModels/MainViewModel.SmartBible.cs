using System.Collections.ObjectModel;
using System.Globalization;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.Core.Localization;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Extensions.DependencyInjection;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// 1.0.12 smart Bible search: scope chips, book prefix, tolerant word search grouped by chapter,
/// "did you mean", recent searches, and the in-chapter find bar (Ctrl+F).
/// </summary>
public sealed partial class MainViewModel
{
    private const int MaxRecentBibleSearches = 10;

    private BibleSearchScopeKind? chosenBibleScopeKind;
    private BibleSearchScope effectiveBibleScope = BibleSearchScope.AllBible;
    private string? openBibleBook;
    private int? openBibleChapter;
    private IReadOnlyList<string> queryBibleBooks = [];
    private int? queryBibleChapter;
    private string bibleDidYouMean = string.Empty;
    private BibleListKind bibleListKind = BibleListKind.None;
    private (BibleNavigationResult Result, string Query)? lastBibleSearchResult;
    private bool isBibleFindBarOpen;
    private string bibleFindText = string.Empty;
    private string bibleFindStatus = string.Empty;
    private readonly List<BibleNavigationItemViewModel> bibleFindMatches = [];
    private int bibleFindIndex = -1;

    private enum BibleListKind
    {
        None,
        Books,
        Chapters,
        ChapterVerses,
        SearchResults
    }

    /// <summary>Word searches run this session, newest first.</summary>
    public ObservableCollection<string> RecentBibleSearches { get; } = [];

    public bool HasRecentBibleSearches => RecentBibleSearches.Count > 0;

    // ---- Scope chips ----

    /// <summary>
    /// 1.0.13 phase 4: where the words are looked for, above the search box: "Search in 1 Samuel",
    /// "Search in 1 Samuel 1", or the whole Bible when no book is open. No All / Old / New Testament chips.
    /// </summary>
    public string BibleSearchScopeTitle => effectiveBibleScope.Kind == BibleSearchScopeKind.AllBible
        ? Loc.T("BibleSearch_InAll")
        : Loc.F("BibleSearch_In", DescribeBibleScope(effectiveBibleScope));

    public bool IsBibleScopeBook
    {
        get => effectiveBibleScope.Kind == BibleSearchScopeKind.Book;
        set => ChooseBibleScope(value, BibleSearchScopeKind.Book);
    }

    public bool IsBibleScopeChapter
    {
        get => effectiveBibleScope.Kind == BibleSearchScopeKind.Chapter;
        set => ChooseBibleScope(value, BibleSearchScopeKind.Chapter);
    }

    /// <summary>The book the Book chip means: the one typed in the box, else the open one.</summary>
    private IReadOnlyList<string> CurrentScopeBooks =>
        queryBibleBooks.Count > 0
            ? queryBibleBooks
            : openBibleBook is null ? [] : [openBibleBook];

    private int? CurrentScopeChapter =>
        queryBibleBooks.Count == 1 && queryBibleChapter is not null
            ? queryBibleChapter
            : queryBibleBooks.Count == 0 ? openBibleChapter : null;

    public bool HasBibleScopeBook => CurrentScopeBooks.Count > 0;

    public bool HasBibleScopeChapter => CurrentScopeBooks.Count == 1 && CurrentScopeChapter is not null;

    public string BibleScopeBookLabel =>
        Loc.F("BibleScope_Book", string.Join(", ", CurrentScopeBooks.Select(Localizer.Instance.BookName)));

    public string BibleScopeChapterLabel =>
        HasBibleScopeChapter
            ? Loc.F("BibleScope_Chapter", Localizer.Instance.BookReference(CurrentScopeBooks[0], CurrentScopeChapter!.Value))
            : string.Empty;

    // ---- Did you mean / back / hints ----

    public string BibleDidYouMean
    {
        get => bibleDidYouMean;
        private set
        {
            if (SetProperty(ref bibleDidYouMean, value))
            {
                OnPropertyChanged(nameof(HasBibleDidYouMean));
                OnPropertyChanged(nameof(BibleDidYouMeanText));
            }
        }
    }

    public bool HasBibleDidYouMean => !string.IsNullOrWhiteSpace(BibleDidYouMean);

    public string BibleDidYouMeanText => HasBibleDidYouMean ? Loc.F("Bible_DidYouMean", BibleDidYouMean) : string.Empty;

    public bool IsBibleSearchResultsShown => bibleListKind == BibleListKind.SearchResults;

    public bool CanGoBackToBibleResults => lastBibleSearchResult is not null && bibleListKind != BibleListKind.SearchResults;

    public bool IsBibleChapterOpen => bibleListKind == BibleListKind.ChapterVerses;

    public RelayCommand AcceptBibleDidYouMeanCommand => acceptBibleDidYouMeanCommand ??= new RelayCommand(() =>
    {
        if (HasBibleDidYouMean)
        {
            BibleSearchText = BibleDidYouMean;
        }
    });

    public RelayCommand BackToBibleResultsCommand => backToBibleResultsCommand ??= new RelayCommand(BackToBibleResults);

    public RelayCommand<string> RunRecentBibleSearchCommand => runRecentBibleSearchCommand ??= new RelayCommand<string>(
        text =>
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                BibleSearchText = text;
            }
        },
        text => !string.IsNullOrWhiteSpace(text));

    private RelayCommand? acceptBibleDidYouMeanCommand;
    private RelayCommand? backToBibleResultsCommand;
    private RelayCommand<string>? runRecentBibleSearchCommand;

    // ---- Find bar (Ctrl+F in an open chapter) ----

    public bool IsBibleFindBarOpen
    {
        get => isBibleFindBarOpen;
        private set => SetProperty(ref isBibleFindBarOpen, value);
    }

    public string BibleFindText
    {
        get => bibleFindText;
        set
        {
            if (SetProperty(ref bibleFindText, value ?? string.Empty))
            {
                UpdateBibleFindMatches(moveToFirst: true);
            }
        }
    }

    public string BibleFindStatus
    {
        get => bibleFindStatus;
        private set => SetProperty(ref bibleFindStatus, value);
    }

    public RelayCommand BibleFindNextCommand => bibleFindNextCommand ??= new RelayCommand(() => MoveBibleFind(1));

    public RelayCommand BibleFindPreviousCommand => bibleFindPreviousCommand ??= new RelayCommand(() => MoveBibleFind(-1));

    public RelayCommand CloseBibleFindBarCommand => closeBibleFindBarCommand ??= new RelayCommand(CloseBibleFindBar);

    private RelayCommand? bibleFindNextCommand;
    private RelayCommand? bibleFindPreviousCommand;
    private RelayCommand? closeBibleFindBarCommand;

    /// <summary>Opens the find bar when a chapter is shown. Returns false when there is no chapter.</summary>
    public bool OpenBibleFindBar()
    {
        if (!IsBibleMode || !IsBibleChapterOpen)
        {
            return false;
        }

        IsBibleFindBarOpen = true;
        UpdateBibleFindMatches(moveToFirst: false);
        return true;
    }

    public void CloseBibleFindBar()
    {
        IsBibleFindBarOpen = false;
        bibleFindText = string.Empty;
        OnPropertyChanged(nameof(BibleFindText));
        ClearBibleFindMarks();
        BibleFindStatus = string.Empty;
    }

    public void MoveBibleFind(int offset)
    {
        if (bibleFindMatches.Count == 0)
        {
            return;
        }

        bibleFindIndex = (bibleFindIndex + offset + bibleFindMatches.Count) % bibleFindMatches.Count;
        SelectedBibleNavigationItem = bibleFindMatches[bibleFindIndex];
        BibleScrollRequested?.Invoke(bibleFindMatches[bibleFindIndex]);
        BibleFindStatus = Loc.F("BibleFind_Status", bibleFindIndex + 1, bibleFindMatches.Count);
    }

    private void UpdateBibleFindMatches(bool moveToFirst)
    {
        ClearBibleFindMarks();
        var words = BibleTextNormalizer.Tokenize(bibleFindText).Select(token => token.Stem).Distinct().ToList();
        if (!IsBibleFindBarOpen || words.Count == 0)
        {
            BibleFindStatus = string.Empty;
            return;
        }

        foreach (var item in BibleNavigationItems.Where(item => item.Verse is not null))
        {
            var tokens = BibleTextNormalizer.Tokenize(item.Verse!.Text);
            var matched = new HashSet<string>(StringComparer.Ordinal);
            var all = true;
            foreach (var word in words)
            {
                var found = tokens.Where(token => token.Stem.StartsWith(word, StringComparison.Ordinal) ||
                                                  token.Folded.StartsWith(word, StringComparison.Ordinal))
                    .Select(token => token.Stem)
                    .ToList();
                if (found.Count == 0)
                {
                    all = false;
                    break;
                }

                matched.UnionWith(found);
            }

            if (all)
            {
                item.IsFindMatch = true;
                item.HighlightStems = string.Join(' ', matched);
                bibleFindMatches.Add(item);
            }
        }

        if (bibleFindMatches.Count == 0)
        {
            BibleFindStatus = Loc.T("BibleFind_NoMatch");
            return;
        }

        bibleFindIndex = -1;
        if (moveToFirst)
        {
            MoveBibleFind(1);
        }
        else
        {
            BibleFindStatus = Loc.F("BibleFind_Status", 0, bibleFindMatches.Count);
        }
    }

    private void ClearBibleFindMarks()
    {
        foreach (var item in bibleFindMatches)
        {
            item.IsFindMatch = false;
            if (!item.IsSearchHit)
            {
                item.HighlightStems = string.Empty;
            }
        }

        bibleFindMatches.Clear();
        bibleFindIndex = -1;
    }

    // ---- Scope handling ----

    private void ChooseBibleScope(bool isChecked, BibleSearchScopeKind kind)
    {
        if (!isChecked)
        {
            return;
        }

        chosenBibleScopeKind = kind;
        RaiseBibleScopeProperties();
        if (!string.IsNullOrWhiteSpace(BibleSearchText) && !IsBibleReferenceText(BibleSearchText))
        {
            _ = SearchBibleAsync();
        }
    }

    private BibleSearchScope? BuildChosenBibleScope(string queryText)
    {
        // "Jean lumière" typed after the chip of another book was chosen: the book typed decides.
        var typedBooks = BibleSmartQueryParser.Parse(queryText).Books.Select(book => book.Name).ToList();
        if (chosenBibleScopeKind is not null && typedBooks.Count > 0 && !typedBooks.SequenceEqual(CurrentScopeBooks))
        {
            chosenBibleScopeKind = null;
        }

        return chosenBibleScopeKind switch
        {
            null => null,
            BibleSearchScopeKind.AllBible => BibleSearchScope.AllBible,
            BibleSearchScopeKind.OldTestament => BibleSearchScope.OldTestament,
            BibleSearchScopeKind.NewTestament => BibleSearchScope.NewTestament,
            BibleSearchScopeKind.Book when CurrentScopeBooks.Count > 0 => BibleSearchScope.ForBooks(CurrentScopeBooks),
            BibleSearchScopeKind.Chapter when HasBibleScopeChapter => BibleSearchScope.ForChapter(CurrentScopeBooks[0], CurrentScopeChapter!.Value),
            _ => BibleSearchScope.AllBible
        };
    }

    /// <summary>What is open decides the default scope: an open chapter, else an open book, else everything.</summary>
    private BibleSearchScope BuildOpenBibleScope()
    {
        if (openBibleBook is null)
        {
            return BibleSearchScope.AllBible;
        }

        return openBibleChapter is null
            ? BibleSearchScope.ForBook(openBibleBook)
            : BibleSearchScope.ForChapter(openBibleBook, openBibleChapter.Value);
    }

    private void SetEffectiveBibleScope(BibleSearchScope scope)
    {
        effectiveBibleScope = scope;
        RaiseBibleScopeProperties();
    }

    private void RaiseBibleScopeProperties()
    {
        OnPropertyChanged(nameof(BibleSearchScopeTitle));
        OnPropertyChanged(nameof(IsBibleScopeBook));
        OnPropertyChanged(nameof(IsBibleScopeChapter));
        OnPropertyChanged(nameof(HasBibleScopeBook));
        OnPropertyChanged(nameof(HasBibleScopeChapter));
        OnPropertyChanged(nameof(BibleScopeBookLabel));
        OnPropertyChanged(nameof(BibleScopeChapterLabel));
    }

    /// <summary>Records what the list now shows; a newly opened chapter or book resets a chosen scope.</summary>
    private void SetBibleListKind(BibleListKind kind, string? book = null, int? chapter = null)
    {
        if (kind == BibleListKind.Books)
        {
            // Back to the list of books: no book chosen, the words are looked for in the whole Bible.
            chosenBibleScopeKind = null;
            openBibleBook = null;
            openBibleChapter = null;
            queryBibleBooks = [];
            queryBibleChapter = null;
            SetEffectiveBibleScope(BibleSearchScope.AllBible);
        }

        if (kind is BibleListKind.ChapterVerses or BibleListKind.Chapters)
        {
            if (!string.Equals(openBibleBook, book, StringComparison.OrdinalIgnoreCase) || openBibleChapter != chapter)
            {
                chosenBibleScopeKind = null;
            }

            openBibleBook = book;
            openBibleChapter = chapter;
            queryBibleBooks = [];
            queryBibleChapter = null;
            SetEffectiveBibleScope(BuildOpenBibleScope());
        }

        if (kind != BibleListKind.SearchResults)
        {
            BibleDidYouMean = string.Empty;
        }

        if (kind != BibleListKind.ChapterVerses && IsBibleFindBarOpen)
        {
            CloseBibleFindBar();
        }

        bibleListKind = kind;
        OnPropertyChanged(nameof(IsBibleSearchResultsShown));
        OnPropertyChanged(nameof(CanGoBackToBibleResults));
        OnPropertyChanged(nameof(IsBibleChapterOpen));
    }

    private static bool IsBibleReferenceText(string text) =>
        BibleReferenceParser.TryParseLoose(text.Trim(), out var reference) && reference.IsValid;

    // ---- Search ----

    /// <summary>
    /// Word search through the separate index. Returns null when the index cannot be used, so the
    /// caller falls back to the previous plain search.
    /// </summary>
    private async Task<BibleNavigationResult?> BuildSmartBibleNavigationAsync(string queryText, CancellationToken cancellationToken)
    {
        var translationId = GetEffectiveBibleTranslationId();
        var language = SelectedBibleTranslation?.Language
                       ?? BibleTranslations.FirstOrDefault(option => option.Id == translationId)?.Language
                       ?? "English";
        var request = new SmartBibleSearchRequest(
            queryText,
            translationId,
            language,
            BuildChosenBibleScope(queryText),
            BuildOpenBibleScope());

        SmartBibleSearchResponse? response;
        try
        {
            response = await Task.Run(async () =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<SmartBibleSearchService>();
                if (!service.Index.IsReady)
                {
                    // Never make the operator wait: build in the background and answer with the
                    // plain search meanwhile.
                    _ = WarmSmartBibleSearchAsync();
                    return null;
                }

                return await service.SearchAsync(request, cancellationToken);
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            App.LogStartupError("Smart Bible search failed; using the plain search.", ex);
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (response is null)
        {
            return null;
        }

        // A chosen chip keeps the book and chapter it names; forgetting them here hid the chip as
        // soon as it was clicked, and the next search silently looked in the whole Bible.
        if (request.ChosenScope is not { Kind: BibleSearchScopeKind.Book or BibleSearchScopeKind.Chapter })
        {
            queryBibleBooks = response.ScopeFromQuery ? response.Query.Books.Select(book => book.Name).ToList() : [];
            queryBibleChapter = response.ScopeFromQuery ? response.Query.Chapter : null;
        }

        SetEffectiveBibleScope(response.Scope);
        BibleDidYouMean = response.DidYouMean ?? string.Empty;

        var stems = string.Join(' ', response.HighlightStems);
        var verses = response.Hits.Select(hit => new BibleVerseResultViewModel(hit.Result)).ToList();
        var groups = verses
            .Select((verse, rank) => (verse, rank))
            .GroupBy(pair => (pair.verse.BookOrder, pair.verse.Chapter))
            .OrderBy(group => group.Min(pair => pair.rank))
            .ToList();
        var items = new List<BibleNavigationItemViewModel>(verses.Count + groups.Count);
        foreach (var group in groups)
        {
            var first = group.First().verse;
            items.Add(BibleNavigationItemViewModel.ForSearchGroup(first.BookId, first.BookName, first.BookOrder, first.Chapter, group.Count()));
            items.AddRange(group.OrderBy(pair => pair.rank).Select(pair => BibleNavigationItemViewModel.ForSearchHit(pair.verse, stems)));
        }

        var milliseconds = Math.Max(1, (int)Math.Round(response.Elapsed.TotalMilliseconds));
        var status = Loc.F(
            "Status_SmartBibleResults",
            Loc.Count(verses.Count, "Count_BibleResult_One", "Count_BibleResult_Many"),
            Loc.Count(groups.Count, "Count_Chapter_One", "Count_Chapter_Many"),
            milliseconds.ToString(CultureInfo.CurrentCulture));
        if (response.WidenedToAllBible)
        {
            status = Loc.F("Status_SmartBibleWidened", DescribeBibleScope(request.OpenScope!)) + " " + status;
        }

        App.LogStartupMessage($"Smart Bible search: {verses.Count} results, scope={response.Scope.Kind}, {milliseconds} ms (rank {response.RankTime.TotalMilliseconds:F0} ms).");
        return new BibleNavigationResult(items, verses, status, AutoPreviewFirstVerse: false);
    }

    private static string DescribeBibleScope(BibleSearchScope scope) => scope.Kind switch
    {
        BibleSearchScopeKind.Chapter when scope.Chapter is not null && scope.BookNames.Count == 1 =>
            Localizer.Instance.BookReference(scope.BookNames[0], scope.Chapter.Value),
        BibleSearchScopeKind.Book => string.Join(", ", scope.BookNames.Select(Localizer.Instance.BookName)),
        BibleSearchScopeKind.OldTestament => Loc.T("BibleScope_OT"),
        BibleSearchScopeKind.NewTestament => Loc.T("BibleScope_NT"),
        _ => Loc.T("BibleScope_All")
    };

    /// <summary>A loosely written single book name ("tesalonicien", "1 thes") lists that book.</summary>
    private static IReadOnlyList<BibleNavigationItemViewModel> FindLooseBookItems(string queryText)
    {
        var trimmed = queryText.Trim();
        if (trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(part => part is not ("1" or "2" or "3")) != 1)
        {
            return [];
        }

        var match = BibleBookResolver.Resolve(trimmed);
        return match.Kind is BibleBookMatchKind.Prefix or BibleBookMatchKind.Fuzzy
            ? match.Books.Select(book => BibleNavigationItemViewModel.ForBook(book.Id, book.Name, book.ShortName, book.BookOrder)).ToList()
            : [];
    }

    /// <summary>Remembers a word search for this session (most recent first, no duplicates).</summary>
    public void RememberBibleSearch(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrWhiteSpace(value) || IsBibleReferenceText(value))
        {
            return;
        }

        var existing = RecentBibleSearches.FirstOrDefault(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            RecentBibleSearches.Remove(existing);
        }

        RecentBibleSearches.Insert(0, value);
        while (RecentBibleSearches.Count > MaxRecentBibleSearches)
        {
            RecentBibleSearches.RemoveAt(RecentBibleSearches.Count - 1);
        }

        OnPropertyChanged(nameof(HasRecentBibleSearches));
    }

    /// <summary>A click on a found verse: open its chapter, scrolled to that verse.</summary>
    private async Task OpenBibleSearchHitAsync(BibleNavigationItemViewModel item)
    {
        if (item.Verse is null)
        {
            return;
        }

        KeepBibleSearchResults();
        var reference = new BibleReference(item.Verse.BookName, item.Verse.Chapter, item.Verse.Verse, true, string.Empty);
        var result = await BuildReferenceNavigationAsync(reference, CancellationToken.None);
        suppressBibleSearchQueue = true;
        BibleSearchText = Localizer.Instance.BookReference(item.Verse.BookName, item.Verse.Chapter, item.Verse.Verse);
        suppressBibleSearchQueue = false;
        ApplyBibleNavigationResult(result, selectExactOrKeywordVerse: true);
        StatusText = result.StatusText;
    }

    /// <summary>Before a chapter opens from the results (its heading or a verse): "Back to results" needs them.</summary>
    private void KeepBibleSearchResults()
    {
        if (bibleListKind == BibleListKind.SearchResults)
        {
            RememberBibleSearch(BibleSearchText);
            lastBibleSearchResult = (new BibleNavigationResult(
                BibleNavigationItems.ToList(),
                BibleResults.ToList(),
                StatusText,
                AutoPreviewFirstVerse: false), BibleSearchText);
        }
    }

    /// <summary>Enter on a found verse: project it.</summary>
    public async Task ProjectBibleSearchHitAsync(BibleNavigationItemViewModel item)
    {
        if (item.Verse is null)
        {
            return;
        }

        RememberBibleSearch(BibleSearchText);
        SelectedBibleNavigationItem = item;
        SelectedBibleVerse = item.Verse;
        await ProjectCurrentBibleSelectionAsync();
    }

    private void BackToBibleResults()
    {
        if (lastBibleSearchResult is not { } last)
        {
            return;
        }

        suppressBibleSearchQueue = true;
        BibleSearchText = last.Query;
        suppressBibleSearchQueue = false;
        BibleResults.ReplaceAll(last.Result.Verses);
        BibleNavigationItems.ReplaceAll(last.Result.Items);
        SetBibleListKind(BibleListKind.SearchResults);
        SelectedBibleNavigationItem = null;
        StatusText = last.Result.StatusText;
        if (BibleNavigationItems.Count > 0)
        {
            BibleScrollRequested?.Invoke(BibleNavigationItems[0]);
        }
    }

    /// <summary>Builds the word index and loads the current vocabulary in the background after startup.</summary>
    private int smartBibleWarmUpStarted;

    private async Task WarmSmartBibleSearchAsync()
    {
        if (Interlocked.Exchange(ref smartBibleWarmUpStarted, 1) == 1)
        {
            return;
        }

        try
        {
            var translationId = GetEffectiveBibleTranslationId();
            var language = SelectedBibleTranslation?.Language ?? "English";
            await Task.Run(async () =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<SmartBibleSearchService>();
                var started = System.Diagnostics.Stopwatch.StartNew();
                await service.Index.EnsureReadyAsync();
                await service.SearchAsync(new SmartBibleSearchRequest("amen", translationId, language, MaxResults: 1));
                App.LogStartupMessage(
                    $"Bible word index ready in {started.ElapsedMilliseconds} ms " +
                    $"(built in {service.Index.LastBuildDuration.TotalMilliseconds:F0} ms; 0 = reused) at {service.Index.IndexPath}.");
            });

            // A word search typed while the index was being prepared got the plain search: run it
            // again so the operator sees the full results without retyping.
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (IsBibleMode &&
                    bibleListKind != BibleListKind.SearchResults &&
                    !string.IsNullOrWhiteSpace(BibleSearchText) &&
                    !IsBibleReferenceText(BibleSearchText) &&
                    BibleReferenceParser.FindMatchingBooks(BibleSearchText, 1).Count == 0)
                {
                    QueueBibleSearch();
                }
            });
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref smartBibleWarmUpStarted, 0);
            App.LogStartupError("Bible word index could not be prepared; the plain Bible search stays available.", ex);
        }
    }
}

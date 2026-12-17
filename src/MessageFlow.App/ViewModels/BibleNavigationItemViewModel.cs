using MessageFlow.App.Infrastructure;
using MessageFlow.Core.Localization;

namespace MessageFlow.App.ViewModels;

public sealed class BibleNavigationItemViewModel : ObservableObject
{
    private bool isFindMatch;
    private string highlightStems = string.Empty;

    private BibleNavigationItemViewModel(
        string itemType,
        int bookId,
        string bookName,
        int bookOrder,
        int? chapter,
        BibleVerseResultViewModel? verse,
        string primaryText,
        string secondaryText,
        string previewText)
    {
        ItemType = itemType;
        BookId = bookId;
        BookName = bookName;
        BookOrder = bookOrder;
        Chapter = chapter;
        Verse = verse;
        PrimaryText = primaryText;
        SecondaryText = secondaryText;
        PreviewText = previewText;
    }

    public string ItemType { get; }

    public int BookId { get; }

    public string BookName { get; }

    public int BookOrder { get; }

    public int? Chapter { get; }

    public BibleVerseResultViewModel? Verse { get; }

    public string PrimaryText { get; }

    public string SecondaryText { get; }

    public string PreviewText { get; }

    public bool IsBook => Verse is null && Chapter is null;

    /// <summary>A chapter to open: a chapter row of a book, or the heading of a group of search results.</summary>
    public bool IsChapter => Verse is null && Chapter is not null;

    /// <summary>Heading of one chapter's search results ("Jean 1 · 3 résultats").</summary>
    public bool IsGroupHeader => ItemType == "Group";

    /// <summary>A verse found by a word search: a click opens its chapter, Enter projects it.</summary>
    public bool IsSearchHit { get; private init; }

    /// <summary>Search stems to highlight in <see cref="PreviewText"/>, separated by spaces.</summary>
    public string HighlightStems
    {
        get => highlightStems;
        set => SetProperty(ref highlightStems, value ?? string.Empty);
    }

    /// <summary>The words of <see cref="PreviewText"/> to highlight, "start+length" separated by spaces.</summary>
    public string HighlightRanges { get; private init; } = string.Empty;

    /// <summary>True while the in-chapter find bar matches this verse.</summary>
    public bool IsFindMatch
    {
        get => isFindMatch;
        set => SetProperty(ref isFindMatch, value);
    }

    public bool IsVerse => Verse is not null;

    public static BibleNavigationItemViewModel ForBook(
        int bookId,
        string bookName,
        string shortName,
        int bookOrder)
    {
        var displayName = Localizer.Instance.BookName(bookName);
        return new BibleNavigationItemViewModel(
            "Book",
            bookId,
            bookName,
            bookOrder,
            null,
            null,
            displayName,
            Localizer.Instance.Get("Bible_Book"),
            Localizer.Instance.Get("Bible_SelectBookHint"));
    }

    public static BibleNavigationItemViewModel ForChapter(
        int bookId,
        string bookName,
        int bookOrder,
        int chapter,
        int verseCount)
    {
        var verseLabel = Localizer.Instance.Count(
            verseCount,
            "Count_Verse_One",
            "Count_Verse_Many");
        var displayName = Localizer.Instance.BookName(bookName);
        return new BibleNavigationItemViewModel(
            "Chapter",
            bookId,
            bookName,
            bookOrder,
            chapter,
            null,
            Localizer.Instance.BookReference(bookName, chapter),
            Localizer.Instance.Format("Bible_ChapterMeta", verseLabel),
            Localizer.Instance.Get("Bible_SelectChapterHint"));
    }

    public static BibleNavigationItemViewModel ForVerse(BibleVerseResultViewModel verse)
    {
        return new BibleNavigationItemViewModel(
            "Verse",
            verse.BookId,
            verse.BookName,
            verse.BookOrder,
            verse.Chapter,
            verse,
            verse.DisplayLine,
            verse.MetaLine,
            verse.PreviewText);
    }

    public static BibleNavigationItemViewModel ForSearchGroup(
        int bookId,
        string bookName,
        int bookOrder,
        int chapter,
        int resultCount)
    {
        return new BibleNavigationItemViewModel(
            "Group",
            bookId,
            bookName,
            bookOrder,
            chapter,
            null,
            Localizer.Instance.BookReference(bookName, chapter),
            Localizer.Instance.Count(resultCount, "Count_BibleResult_One", "Count_BibleResult_Many"),
            Localizer.Instance.Get("Bible_SelectChapterHint"));
    }

    /// <summary>A verse found inside a book or chapter: only the matched words are highlighted.</summary>
    public static BibleNavigationItemViewModel ForPhraseHit(BibleVerseResultViewModel verse, IReadOnlyList<(int Start, int Length)> matched)
    {
        return new BibleNavigationItemViewModel(
            "Verse",
            verse.BookId,
            verse.BookName,
            verse.BookOrder,
            verse.Chapter,
            verse,
            verse.ReferenceDisplay,
            verse.TranslationAbbreviation,
            verse.Text)
        {
            IsSearchHit = true,
            HighlightRanges = string.Join(' ', matched.Select(range => $"{range.Start}+{range.Length}"))
        };
    }

    /// <summary>A verse found by a word search, with its whole text (so no matched word is cut off).</summary>
    public static BibleNavigationItemViewModel ForSearchHit(BibleVerseResultViewModel verse, string highlightStems)
    {
        return new BibleNavigationItemViewModel(
            "Verse",
            verse.BookId,
            verse.BookName,
            verse.BookOrder,
            verse.Chapter,
            verse,
            verse.ReferenceDisplay,
            verse.TranslationAbbreviation,
            verse.Text)
        {
            IsSearchHit = true,
            HighlightStems = highlightStems
        };
    }
}

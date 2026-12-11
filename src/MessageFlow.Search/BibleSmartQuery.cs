using MessageFlow.Core.Bible;

namespace MessageFlow.Search;

public enum BibleSearchScopeKind
{
    AllBible = 0,
    OldTestament = 1,
    NewTestament = 2,
    Book = 3,
    Chapter = 4
}

/// <summary>Where a Bible word search looks. Book and Chapter carry the canonical book names.</summary>
public sealed record BibleSearchScope(
    BibleSearchScopeKind Kind,
    IReadOnlyList<string> BookNames,
    int? Chapter = null)
{
    public const int LastOldTestamentBookOrder = 39;

    public static BibleSearchScope AllBible { get; } = new(BibleSearchScopeKind.AllBible, []);

    public static BibleSearchScope OldTestament { get; } = new(BibleSearchScopeKind.OldTestament, []);

    public static BibleSearchScope NewTestament { get; } = new(BibleSearchScopeKind.NewTestament, []);

    public static BibleSearchScope ForBook(string bookName) => new(BibleSearchScopeKind.Book, [bookName]);

    public static BibleSearchScope ForBooks(IReadOnlyList<string> bookNames) => new(BibleSearchScopeKind.Book, bookNames);

    public static BibleSearchScope ForChapter(string bookName, int chapter) =>
        new(BibleSearchScopeKind.Chapter, [bookName], chapter);

    /// <summary>The book orders this scope allows, or null for no book restriction inside the range.</summary>
    public IReadOnlyList<int>? BookOrders =>
        Kind is BibleSearchScopeKind.Book or BibleSearchScopeKind.Chapter
            ? BookNames.Select(name => BibleBookResolver.FindByName(name)?.BookOrder ?? -1).Where(order => order > 0).ToList()
            : null;

    public (int Min, int Max) BookOrderRange => Kind switch
    {
        BibleSearchScopeKind.OldTestament => (1, LastOldTestamentBookOrder),
        BibleSearchScopeKind.NewTestament => (LastOldTestamentBookOrder + 1, 66),
        _ => (1, 999)
    };

    public bool Contains(int bookOrder, int chapter)
    {
        var (min, max) = BookOrderRange;
        if (bookOrder < min || bookOrder > max)
        {
            return false;
        }

        var orders = BookOrders;
        if (orders is not null && !orders.Contains(bookOrder))
        {
            return false;
        }

        return Kind != BibleSearchScopeKind.Chapter || Chapter == chapter;
    }
}

/// <summary>
/// A Bible search box entry split into an optional book (and chapter) prefix and the words to
/// find: "1 Th trompette archange", "Jean lumière ténèbres", "1 Co 15 corruptible".
/// </summary>
public sealed record BibleSmartQuery(
    string OriginalText,
    IReadOnlyList<BibleBook> Books,
    BibleBookMatchKind BookMatchKind,
    string BookText,
    int? Chapter,
    IReadOnlyList<string> Words,
    IReadOnlyList<string> AllWords)
{
    public bool HasBook => Books.Count > 0;

    public BibleSearchScope? BookScope =>
        !HasBook
            ? null
            : Chapter is not null && Books.Count == 1
                ? BibleSearchScope.ForChapter(Books[0].Name, Chapter.Value)
                : BibleSearchScope.ForBooks(Books.Select(book => book.Name).ToList());
}

public static class BibleSmartQueryParser
{
    /// <summary>
    /// Splits the text. The book prefix is only taken when words or a chapter number follow it,
    /// so a plain word search is never mistaken for a book unless the operator meant it.
    /// </summary>
    public static BibleSmartQuery Parse(string? text)
    {
        var original = text?.Trim() ?? string.Empty;
        var parts = original
            .Split([' ', '\t', ',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .ToList();
        var allWords = WordsOf(parts);

        // Longest book prefix first: "1 Thessaloniciens", "Cantique des cantiques", "Jean".
        for (var take = Math.Min(4, parts.Count); take >= 1; take--)
        {
            var bookText = string.Join(' ', parts.Take(take));
            if (bookText.Any(char.IsDigit) && !StartsWithBookNumber(parts))
            {
                continue;
            }

            if (parts.Skip(1).Take(take - 1).Any(part => part.Any(char.IsDigit)))
            {
                continue;
            }

            if (take == 1 && IsBookNumberOnly(parts[0]))
            {
                continue;
            }

            var rest = parts.Skip(take).ToList();
            int? chapter = null;
            if (rest.Count > 0 && TryParseChapter(rest[0], out var parsedChapter))
            {
                chapter = parsedChapter;
                rest.RemoveAt(0);
            }

            var words = WordsOf(rest);
            if (words.Count == 0)
            {
                continue;
            }

            var hasNumber = StartsWithBookNumber(parts);
            // Abbreviations and typing mistakes are only forgiven on a one-word name ("1 thes",
            // "tesalonicien"); names of several words must be written in full ("Cantique des cantiques").
            var nameWords = parts.Take(take).Count(part => !IsBookNumberOnly(part));
            var match = BibleBookResolver.Resolve(bookText, allowLoose: nameWords <= 1);
            if (!match.IsMatch)
            {
                continue;
            }

            // Two-letter abbreviations ("Ps", "Jn") need a number around them to count as a book.
            var letters = BibleTextNormalizer.Fold(bookText.Where(char.IsLetter).ToArray());
            if (letters.Length < 3 && !hasNumber && chapter is null)
            {
                continue;
            }

            return new BibleSmartQuery(original, match.Books, match.Kind, bookText, chapter, words, allWords);
        }

        return new BibleSmartQuery(original, [], BibleBookMatchKind.None, string.Empty, null, allWords, allWords);
    }

    /// <summary>The same text read as words only, without a book prefix.</summary>
    public static BibleSmartQuery WithoutBook(BibleSmartQuery query) =>
        new(query.OriginalText, [], BibleBookMatchKind.None, string.Empty, null, query.AllWords, query.AllWords);

    private static IReadOnlyList<string> WordsOf(IEnumerable<string> parts)
    {
        return parts
            .SelectMany(part => BibleTextNormalizer.Tokenize(part))
            .Select(token => token.Folded)
            .Where(word => word.Length > 0 && !word.All(char.IsDigit))
            .ToList();
    }

    private static bool StartsWithBookNumber(IReadOnlyList<string> parts) =>
        parts.Count > 0 && parts[0].Length >= 1 && parts[0][0] is '1' or '2' or '3' &&
        (parts[0].Length == 1 || char.IsLetter(parts[0][1]));

    private static bool IsBookNumberOnly(string part) => part is "1" or "2" or "3";

    private static bool TryParseChapter(string part, out int chapter)
    {
        var digits = part.Split(':', '.')[0];
        return int.TryParse(digits, out chapter) && chapter is > 0 and <= 150;
    }
}

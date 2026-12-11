using System.Text.RegularExpressions;
using MessageFlow.Core.Bible;
using MessageFlow.Core.Localization;

namespace MessageFlow.Search;

public static partial class BibleReferenceParser
{
    private static readonly Dictionary<string, string> BookAliases = CreateBookAliases();

    public static BibleReference Parse(string value)
    {
        if (TryParse(value, out var reference))
        {
            return reference;
        }

        return new BibleReference(string.Empty, 0, null, false, "Enter a Bible reference such as John 3:16.");
    }

    public static bool TryParse(string value, out BibleReference reference)
    {
        reference = new BibleReference(string.Empty, 0, null, false, string.Empty);
        var normalized = NormalizeSpaces(value);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        var match = ReferenceRegex().Match(normalized);
        if (!match.Success)
        {
            return false;
        }

        var bookInput = match.Groups["book"].Value;
        if (!TryNormalizeBookName(bookInput, out var bookName))
        {
            reference = new BibleReference(string.Empty, 0, null, false, $"Unknown Bible book: {bookInput}.");
            return false;
        }

        if (!int.TryParse(match.Groups["chapter"].Value, out var chapter) || chapter <= 0)
        {
            reference = new BibleReference(bookName, 0, null, false, "Chapter must be a positive number.");
            return false;
        }

        int? verse = null;
        if (match.Groups["verse"].Success)
        {
            if (!int.TryParse(match.Groups["verse"].Value, out var parsedVerse) || parsedVerse <= 0)
            {
                reference = new BibleReference(bookName, chapter, null, false, "Verse must be a positive number.");
                return false;
            }

            verse = parsedVerse;
        }

        reference = new BibleReference(bookName, chapter, verse, true, string.Empty);
        return true;
    }

    /// <summary>
    /// Like <see cref="TryParse"/>, and when the book name is not an exact alias, accepts a name
    /// that <see cref="BibleBookResolver"/> recognises as exactly one book: "1 thes 4:16", "1 Co 15".
    /// </summary>
    public static bool TryParseLoose(string value, out BibleReference reference)
    {
        if (TryParse(value, out reference) && reference.IsValid)
        {
            return true;
        }

        var match = ReferenceRegex().Match(NormalizeSpaces(value));
        if (!match.Success)
        {
            return false;
        }

        var books = BibleBookResolver.Resolve(match.Groups["book"].Value);
        if (books.Books.Count != 1 ||
            !int.TryParse(match.Groups["chapter"].Value, out var chapter) ||
            chapter <= 0)
        {
            return false;
        }

        int? verse = null;
        if (match.Groups["verse"].Success)
        {
            if (!int.TryParse(match.Groups["verse"].Value, out var parsedVerse) || parsedVerse <= 0)
            {
                return false;
            }

            verse = parsedVerse;
        }

        reference = new BibleReference(books.Books[0].Name, chapter, verse, true, string.Empty);
        return true;
    }

    /// <summary>Every known book alias (normalized key) with its canonical English book name.</summary>
    public static IEnumerable<KeyValuePair<string, string>> KnownAliases => BookAliases;

    public static bool TryNormalizeBookName(string value, out string bookName)
    {
        return BookAliases.TryGetValue(NormalizeBookKey(value), out bookName!);
    }

    public static IReadOnlyList<BibleBook> FindMatchingBooks(string value, int maxResults = 12)
    {
        var normalized = NormalizeBookKey(StripNumbers(value));
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return [];
        }

        var compact = normalized.Replace(" ", string.Empty, StringComparison.Ordinal);
        var matches = BookAliases
            .Where(alias =>
                alias.Key.StartsWith(normalized, StringComparison.OrdinalIgnoreCase) ||
                alias.Key.Replace(" ", string.Empty, StringComparison.Ordinal)
                    .StartsWith(compact, StringComparison.OrdinalIgnoreCase))
            .Select(alias => alias.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Join(
                BibleBookSeed.All,
                bookName => bookName,
                book => book.Name,
                (_, book) => book,
                StringComparer.OrdinalIgnoreCase)
            .OrderBy(book => book.BookOrder)
            .Take(Math.Clamp(maxResults, 1, BibleBookSeed.All.Count))
            .ToList();

        return matches;
    }

    public static string NormalizeBookKey(string value)
    {
        var withoutPeriods = value.Replace(".", string.Empty, StringComparison.Ordinal);
        var normalized = NormalizeSpaces(withoutPeriods).ToLowerInvariant();
        return normalized
            .Replace("first ", "1 ", StringComparison.Ordinal)
            .Replace("second ", "2 ", StringComparison.Ordinal)
            .Replace("third ", "3 ", StringComparison.Ordinal)
            .Replace("1st ", "1 ", StringComparison.Ordinal)
            .Replace("2nd ", "2 ", StringComparison.Ordinal)
            .Replace("3rd ", "3 ", StringComparison.Ordinal);
    }

    private static Dictionary<string, string> CreateBookAliases()
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var book in BibleBookSeed.All)
        {
            AddAlias(aliases, book.Name, book.Name);
            AddAlias(aliases, book.ShortName, book.Name);
        }

        AddAlias(aliases, "Deut", "Deuteronomy");
        AddAlias(aliases, "Josh", "Joshua");
        AddAlias(aliases, "Judg", "Judges");
        AddAlias(aliases, "1 Sam", "1 Samuel");
        AddAlias(aliases, "2 Sam", "2 Samuel");
        AddAlias(aliases, "1 Kgs", "1 Kings");
        AddAlias(aliases, "2 Kgs", "2 Kings");
        AddAlias(aliases, "Psalm", "Psalms");
        AddAlias(aliases, "Psalms", "Psalms");
        AddAlias(aliases, "Ps", "Psalms");
        AddAlias(aliases, "Prov", "Proverbs");
        AddAlias(aliases, "Isa", "Isaiah");
        AddAlias(aliases, "Jer", "Jeremiah");
        AddAlias(aliases, "Matt", "Matthew");
        AddAlias(aliases, "Mk", "Mark");
        AddAlias(aliases, "Mark", "Mark");
        AddAlias(aliases, "Lk", "Luke");
        AddAlias(aliases, "Luke", "Luke");
        AddAlias(aliases, "Jn", "John");
        AddAlias(aliases, "John", "John");
        AddAlias(aliases, "Rom", "Romans");
        AddAlias(aliases, "1 Cor", "1 Corinthians");
        AddAlias(aliases, "2 Cor", "2 Corinthians");
        AddAlias(aliases, "Gal", "Galatians");
        AddAlias(aliases, "Eph", "Ephesians");
        AddAlias(aliases, "Phil", "Philippians");
        AddAlias(aliases, "Col", "Colossians");
        AddAlias(aliases, "1 Thess", "1 Thessalonians");
        AddAlias(aliases, "2 Thess", "2 Thessalonians");
        AddAlias(aliases, "1 Tim", "1 Timothy");
        AddAlias(aliases, "2 Tim", "2 Timothy");
        AddAlias(aliases, "Heb", "Hebrews");
        AddAlias(aliases, "Jas", "James");
        AddAlias(aliases, "James", "James");
        AddAlias(aliases, "Rev", "Revelation");
        AddAlias(aliases, "Revelation", "Revelation");

        foreach (var (alias, canonical) in LocalizedBibleBookNames.FrenchParserAliases())
        {
            AddAlias(aliases, alias, canonical);
        }

        foreach (var (alias, canonical) in LocalizedBibleBookNames.SwahiliParserAliases())
        {
            AddAlias(aliases, alias, canonical);
        }

        return aliases;
    }

    private static void AddAlias(Dictionary<string, string> aliases, string alias, string bookName)
    {
        aliases[NormalizeBookKey(alias)] = bookName;
        aliases[NormalizeBookKey(alias.Replace(" ", string.Empty, StringComparison.Ordinal))] = bookName;
    }

    private static string NormalizeSpaces(string value)
    {
        return SpaceRegex().Replace(value.Trim(), " ");
    }

    private static string StripNumbers(string value)
    {
        var normalized = NormalizeSpaces(value);
        var firstDigit = normalized.IndexOfAny(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']);
        if (firstDigit <= 0)
        {
            return normalized;
        }

        return normalized[..firstDigit].Trim();
    }

    [GeneratedRegex(@"^(?<book>(?:[1-3]\s*)?\p{L}+(?:\s+\p{L}+)*?)\s+(?<chapter>\d{1,3})(?:(?:\s*:\s*|\s+)(?<verse>\d{1,3}))?$")]
    private static partial Regex ReferenceRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();
}

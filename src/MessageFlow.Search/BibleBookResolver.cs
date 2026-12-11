using MessageFlow.Core.Bible;

namespace MessageFlow.Search;

/// <summary>How a typed book name was recognised.</summary>
public enum BibleBookMatchKind
{
    None = 0,
    Exact = 1,
    Prefix = 2,
    Fuzzy = 3
}

/// <summary>The books a typed name can mean (two for "corinthiens" without a number).</summary>
public sealed record BibleBookMatch(IReadOnlyList<BibleBook> Books, BibleBookMatchKind Kind)
{
    public static BibleBookMatch None { get; } = new([], BibleBookMatchKind.None);

    public bool IsMatch => Books.Count > 0;
}

/// <summary>
/// Recognises book names in English, French and Swahili with abbreviations, missing accents and
/// typing mistakes: "1 Th", "1 thes", "tesalonicien", "corintien", "Jean", "Yohana".
/// </summary>
public static class BibleBookResolver
{
    private static readonly Lazy<IReadOnlyList<AliasEntry>> Aliases = new(BuildAliases);

    private static readonly Dictionary<string, BibleBook> BooksByName =
        BibleBookSeed.All.ToDictionary(book => book.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves a typed book name. <paramref name="allowLoose"/> enables prefix and typo matching;
    /// exact aliases are always accepted.
    /// </summary>
    public static BibleBookMatch Resolve(string typed, bool allowLoose = true)
    {
        var (number, letters) = SplitNumber(typed);
        if (letters.Length == 0)
        {
            return BibleBookMatch.None;
        }

        var key = Key(number, letters);
        var exact = Aliases.Value
            .Where(alias => alias.Key == key)
            .Select(alias => alias.Book)
            .Distinct()
            .ToList();
        if (exact.Count > 0)
        {
            return new BibleBookMatch(exact, BibleBookMatchKind.Exact);
        }

        if (!allowLoose || letters.Length < 2 || (number is null && letters.Length < 3))
        {
            return BibleBookMatch.None;
        }

        var candidates = Aliases.Value.Where(alias => alias.Number == number).ToList();

        var prefix = candidates
            .Where(alias => alias.Letters.StartsWith(letters, StringComparison.Ordinal))
            .Select(alias => alias.Book)
            .Distinct()
            .OrderBy(book => book.BookOrder)
            .ToList();
        if (prefix.Count > 0 && (number is not null || (prefix.Count <= 2 && letters.Length >= 4)))
        {
            return new BibleBookMatch(prefix, BibleBookMatchKind.Prefix);
        }

        // A typing mistake is only forgiven on a long name ("tesalonicien") or after a book
        // number ("1 thesalo"): short words such as "lite" or "love" stay words.
        if (letters.Length < (number is null ? 6 : 4))
        {
            return BibleBookMatch.None;
        }

        var allowed = BibleTextNormalizer.AllowedTypos(letters.Length);
        var scored = candidates
            .Where(alias => alias.Letters.Length >= 4)
            .Select(alias => (alias.Book, Distance: BibleTextNormalizer.PrefixEditDistance(letters, alias.Letters, allowed)))
            .Where(item => item.Distance <= allowed)
            .ToList();
        if (scored.Count == 0)
        {
            // Without a number, "corintien" also means 1 and 2 Corinthians: try the numbered names.
            if (number is null)
            {
                var numbered = Aliases.Value
                    .Where(alias => alias.Number is not null && alias.Letters.Length >= 4)
                    .Select(alias => (alias.Book, Distance: BibleTextNormalizer.PrefixEditDistance(letters, alias.Letters, allowed)))
                    .Where(item => item.Distance <= allowed)
                    .ToList();
                if (numbered.Count > 0)
                {
                    var bestNumbered = numbered.Min(item => item.Distance);
                    var books = numbered.Where(item => item.Distance == bestNumbered)
                        .Select(item => item.Book).Distinct().OrderBy(book => book.BookOrder).ToList();
                    return books.Count <= 3
                        ? new BibleBookMatch(books, BibleBookMatchKind.Fuzzy)
                        : BibleBookMatch.None;
                }
            }

            return BibleBookMatch.None;
        }

        var best = scored.Min(item => item.Distance);
        var bestBooks = scored
            .Where(item => item.Distance == best)
            .Select(item => item.Book)
            .Distinct()
            .OrderBy(book => book.BookOrder)
            .ToList();
        return bestBooks.Count <= 3
            ? new BibleBookMatch(bestBooks, BibleBookMatchKind.Fuzzy)
            : BibleBookMatch.None;
    }

    public static BibleBook? FindByName(string? canonicalName)
    {
        return canonicalName is not null && BooksByName.TryGetValue(canonicalName, out var book) ? book : null;
    }

    private static (string? Number, string Letters) SplitNumber(string typed)
    {
        var text = typed.Trim();
        string? number = null;
        if (text.Length > 0 && text[0] is '1' or '2' or '3')
        {
            number = text[0].ToString();
            text = text[1..];
        }
        else
        {
            var lower = text.ToLowerInvariant();
            foreach (var (word, value) in new[] { ("first ", "1"), ("second ", "2"), ("third ", "3"), ("premier ", "1"), ("premiere ", "1"), ("deuxieme ", "2") })
            {
                if (lower.StartsWith(word, StringComparison.Ordinal))
                {
                    number = value;
                    text = text[word.Length..];
                    break;
                }
            }
        }

        var letters = string.Concat(BibleTextNormalizer.Tokenize(text).Select(token => token.Folded));
        return (number, letters);
    }

    private static string Key(string? number, string letters) => number is null ? letters : number + letters;

    private static IReadOnlyList<AliasEntry> BuildAliases()
    {
        var entries = new List<AliasEntry>();
        foreach (var (alias, canonical) in BibleReferenceParser.KnownAliases)
        {
            if (!BooksByName.TryGetValue(canonical, out var book))
            {
                continue;
            }

            var (number, letters) = SplitNumber(alias);
            if (letters.Length == 0 || letters.Any(char.IsDigit))
            {
                continue;
            }

            entries.Add(new AliasEntry(Key(number, letters), number, letters, book));
        }

        return entries
            .DistinctBy(entry => (entry.Key, entry.Book.Name))
            .ToList();
    }

    private sealed record AliasEntry(string Key, string? Number, string Letters, BibleBook Book);
}

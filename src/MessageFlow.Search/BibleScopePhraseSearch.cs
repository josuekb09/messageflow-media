namespace MessageFlow.Search;

/// <summary>A verse of the scope that holds the phrase, and the words of its text that match.</summary>
public sealed record BibleScopeHit(BibleSearchResult Verse, double Score, IReadOnlyList<(int Start, int Length)> Matched);

/// <summary>
/// 1.0.13 (F2): "Search a phrase in 1 Samuel 2". Reads every verse of the book or chapter, so nothing
/// is missed, with the engine of the sermon search (<see cref="PhraseMatcher"/>): typing errors and a
/// missing word allowed, words in the order typed first. The verses are never changed.
/// </summary>
public sealed class BibleScopePhraseSearch
{
    /// <summary>Little words, in the form <see cref="Plain"/> gives them.</summary>
    private static readonly HashSet<string> StopWords = SmartBibleSearchService.StopWords.Select(Plain).ToHashSet(StringComparer.Ordinal);

    private readonly IReadOnlyList<(BibleSearchResult Verse, IReadOnlyList<PhraseMatcher.Token> Tokens)> verses;

    public BibleScopePhraseSearch(IEnumerable<BibleSearchResult> scopeVerses)
    {
        verses = scopeVerses.Select(verse => (verse, Read(verse.Text))).ToList();
    }

    public int VerseCount => verses.Count;

    /// <summary>
    /// The place a reference names: "1 Samuel" = the book, "1 Samuel 2" and "1 Samuel 2:7" = chapter 2.
    /// Null when the text is not a reference to one book.
    /// </summary>
    public static BibleSearchScope? ScopeOf(string? text)
    {
        var typed = (text ?? string.Empty).Trim().TrimEnd(':', '.', ',', '-').TrimEnd();
        if (typed.Length == 0)
        {
            return null;
        }

        if (BibleReferenceParser.TryParseLoose(typed, out var reference) && reference.IsValid)
        {
            return BibleSearchScope.ForChapter(reference.BookName, reference.Chapter);
        }

        // Only letters and the number of the book: "1 Samuel", "Cantique des cantiques".
        if (typed.Skip(1).Any(char.IsDigit))
        {
            return null;
        }

        var nameWords = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(part => part is not ("1" or "2" or "3"));
        var match = BibleBookResolver.Resolve(typed, allowLoose: nameWords == 1);
        return match.Books.Count == 1 ? BibleSearchScope.ForBook(match.Books[0].Name) : null;
    }

    public IReadOnlyList<BibleScopeHit> Search(string? phrase, CancellationToken cancellationToken = default)
    {
        var words = Read(phrase ?? string.Empty);
        if (words.Count == 0)
        {
            return [];
        }

        var content = words.Where(word => word.Number is not null || !StopWords.Contains(word.Folded)).ToList();
        if (content.Count == 0)
        {
            content = [.. words];
        }

        // The last word may still be being typed: "arch" finds "archangel".
        var started = !char.IsWhiteSpace(phrase![^1]) && words[^1] is { Number: null, Folded.Length: >= 3 } last ? last.Folded : null;
        var query = new PhraseMatcher.Query(words, phrase);
        var needed = content.Count <= 2 ? content.Count : (int)Math.Ceiling(content.Count * 0.6);
        var found = new List<(BibleScopeHit Hit, int Words)>();
        foreach (var (verse, original) in verses)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tokens = started is null
                ? original
                : original.Select(token => token.Number is null && token.Folded.StartsWith(started, StringComparison.Ordinal) ? token with { Folded = started } : token).ToList();
            var count = content.Count(word => tokens.Any(token => Same(word, token)));
            if (count == 0)
            {
                continue;
            }

            var match = PhraseMatcher.Find(query, tokens);
            // Inside the phrase, every word of it; elsewhere in the verse, only its real words ("the" is not a match).
            var matched = tokens
                .Where(token => match is not null && token.Start >= match.Start && token.Start < match.Start + match.Length
                    ? words.Any(word => Same(word, token))
                    : match is null && content.Any(word => Same(word, token)))
                .Select(token => (token.Start, token.Length))
                .ToList();
            var score = match is null ? 0.5 * count / content.Count : 0.5 + match.Score;
            found.Add((new BibleScopeHit(verse, score, matched), count));
        }

        // Verses with (nearly) every word; when no verse has them, those with the most words.
        var best = found.Count == 0 ? 0 : found.Max(item => item.Words);
        return found
            .Where(item => item.Words >= Math.Min(needed, best))
            .Select(item => item.Hit)
            .OrderByDescending(hit => Math.Round(hit.Score, 2))
            .ThenBy(hit => hit.Verse.Chapter)
            .ThenBy(hit => hit.Verse.Verse)
            .ToList();
    }

    private static bool Same(PhraseMatcher.Token typed, PhraseMatcher.Token text) =>
        typed.Number is not null || text.Number is not null
            ? typed.Number == text.Number
            : PhraseMatcher.WordsMatch(typed.Folded, text.Folded);

    /// <summary>Words without accents and plurals ("cœurs" = "coeur"), the old English forms as today's.</summary>
    private static IReadOnlyList<PhraseMatcher.Token> Read(string text) =>
        PhraseMatcher.Tokenize(text)
            .Select(token => token.Number is not null
                ? token
                : token with { Folded = Plain(BibleTextNormalizer.Fold(text.AsSpan(token.Start, token.Length))) })
            .ToList();

    private static string Plain(string folded) => folded switch
    {
        "thee" or "thou" or "ye" => "you",
        "thy" or "thine" or "yours" => "your",
        _ => BibleTextNormalizer.Stem(folded)
    };
}

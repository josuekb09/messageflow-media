using System.Diagnostics;
using MessageFlow.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Search;

/// <summary>A verse found by a word search with how well it matched.</summary>
public sealed record SmartBibleHit(
    BibleSearchResult Result,
    int MatchedWords,
    int SearchedWords,
    bool IsExactMatch,
    double Bm25);

/// <summary>Everything the Bible panel shows for one word search.</summary>
public sealed record SmartBibleSearchResponse(
    BibleSmartQuery Query,
    BibleSearchScope Scope,
    bool ScopeFromQuery,
    bool WidenedToAllBible,
    IReadOnlyList<SmartBibleHit> Hits,
    IReadOnlyList<string> HighlightStems,
    IReadOnlyList<string> UnknownWords,
    string? DidYouMean,
    TimeSpan Elapsed,
    bool UsedIndex)
{
    /// <summary>Time spent finding and ranking, before the verse texts were read.</summary>
    public TimeSpan RankTime { get; init; }

    public static SmartBibleSearchResponse Empty(BibleSmartQuery query, BibleSearchScope scope) =>
        new(query, scope, false, false, [], [], [], null, TimeSpan.Zero, false);
}

public sealed record SmartBibleSearchRequest(
    string Text,
    int TranslationId,
    string TranslationLanguage,
    BibleSearchScope? ChosenScope = null,
    BibleSearchScope? OpenScope = null,
    int MaxResults = 200);

/// <summary>
/// Word search over the Bible: free word order, missing words allowed, accents, case and plurals
/// ignored, typing mistakes tolerated, ranked by matched words then BM25. Reads the separate
/// search index and the library database; writes neither.
/// </summary>
public sealed class SmartBibleSearchService
{
    internal static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        // English
        "the", "of", "and", "a", "an", "to", "in", "that", "is", "it", "for", "be", "was", "his", "he",
        "unto", "i", "shall", "they", "with", "not", "all", "my", "them", "him", "me", "which", "but",
        "are", "by", "from", "on", "at", "as", "this", "upon", "s",
        // French
        "le", "la", "les", "de", "des", "du", "et", "un", "une", "au", "aux", "en", "que", "qui", "il",
        "ils", "l", "d", "qu", "n", "ne", "pas", "se", "sa", "son", "ses", "sur", "dans", "par", "pour",
        "est", "j", "je", "nous", "vous", "ce", "c", "y",
        // Kiswahili
        "na", "ya", "wa", "za", "kwa", "katika", "ni", "cha", "vya", "kama", "hata", "juu", "yake",
        "hii", "huyo", "hao", "hiyo", "ili"
    };

    private static readonly Dictionary<string, string[]> EnglishSynonyms = new(StringComparer.Ordinal)
    {
        ["you"] = ["you", "thee", "thou", "ye"],
        ["thee"] = ["you", "thee", "thou", "ye"],
        ["thou"] = ["you", "thee", "thou", "ye"],
        ["ye"] = ["you", "thee", "thou", "ye"],
        ["your"] = ["your", "thy", "thine"],
        ["yours"] = ["your", "thy", "thine"]
    };

    /// <summary>A word in more verses than this is only searched together with other words.</summary>
    private const int CommonWordDocumentCount = 2500;

    private readonly MessageFlowDbContext dbContext;
    private readonly BibleSearchIndex index;

    public SmartBibleSearchService(MessageFlowDbContext dbContext)
        : this(dbContext, BibleSearchIndex.For(BibleSearchIndex.DefaultIndexPath, LibraryPathOf(dbContext)))
    {
    }

    public SmartBibleSearchService(MessageFlowDbContext dbContext, BibleSearchIndex index)
    {
        this.dbContext = dbContext;
        this.index = index;
    }

    public BibleSearchIndex Index => index;

    public static string LibraryPathOf(MessageFlowDbContext dbContext)
    {
        var connectionString = dbContext.Database.GetConnectionString() ?? string.Empty;
        return new SqliteConnectionStringBuilder(connectionString).DataSource;
    }

    public async Task<SmartBibleSearchResponse> SearchAsync(
        SmartBibleSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var query = BibleSmartQueryParser.Parse(request.Text);
        var fallbackScope = request.ChosenScope ?? request.OpenScope ?? BibleSearchScope.AllBible;
        if (query.AllWords.Count == 0)
        {
            return SmartBibleSearchResponse.Empty(query, fallbackScope);
        }

        await index.EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        var vocabulary = index.Vocabulary(request.TranslationId);
        var isEnglish = request.TranslationLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase);

        // A book recognised only loosely ("Mwanzoni" ~ Mwanzo) that is itself a word of this Bible
        // is a word: "Mwanzoni kulikuwako Neno" means "In the beginning was the Word".
        if (query.HasBook &&
            query.BookMatchKind != BibleBookMatchKind.Exact &&
            !query.BookText.Any(char.IsDigit) &&
            BibleTextNormalizer.Tokenize(query.BookText).Any(token => vocabulary.ContainsKey(token.Stem)))
        {
            query = BibleSmartQueryParser.WithoutBook(query);
        }

        var words = query.HasBook ? query.Words : query.AllWords;
        var scope = request.ChosenScope ?? query.BookScope ?? request.OpenScope ?? BibleSearchScope.AllBible;
        var scopeFromQuery = request.ChosenScope is null && query.HasBook;

        // "Jean" is both a book and a word: if every typed word, the book name included, is found
        // together in a verse, the operator was searching words, not a book.
        if (scopeFromQuery &&
            query.BookMatchKind == BibleBookMatchKind.Exact &&
            query.Chapter is null &&
            !query.BookText.Contains(' ') &&
            vocabulary.ContainsKey(BibleTextNormalizer.Stem(BibleTextNormalizer.Fold(query.BookText))))
        {
            var asWords = Rank(query.AllWords, vocabulary, isEnglish, request.OpenScope ?? BibleSearchScope.AllBible, request.TranslationId, request.MaxResults, cancellationToken);
            if (asWords.Hits.Count > 0 && asWords.Hits[0].Matched == asWords.Searched)
            {
                words = query.AllWords;
                scope = request.OpenScope ?? BibleSearchScope.AllBible;
                scopeFromQuery = false;
            }
        }

        var ranked = Rank(words, vocabulary, isEnglish, scope, request.TranslationId, request.MaxResults, cancellationToken);
        var widened = false;
        if (ranked.Hits.Count == 0 && request.ChosenScope is null && !scopeFromQuery && scope.Kind != BibleSearchScopeKind.AllBible)
        {
            ranked = Rank(words, vocabulary, isEnglish, BibleSearchScope.AllBible, request.TranslationId, request.MaxResults, cancellationToken);
            scope = BibleSearchScope.AllBible;
            widened = true;
        }

        var rankTime = stopwatch.Elapsed;
        var results = await LoadResultsAsync(ranked.Hits.Select(hit => hit.VerseId).ToList(), cancellationToken).ConfigureAwait(false);
        var hits = new List<SmartBibleHit>(ranked.Hits.Count);
        foreach (var hit in ranked.Hits)
        {
            if (results.TryGetValue(hit.VerseId, out var result))
            {
                hits.Add(new SmartBibleHit(result, hit.Matched, ranked.Searched, hit.Exact == ranked.Searched, hit.Bm25));
            }
        }

        // 1.0.13 phase 4, the engine of the sermon search: a phrase of two words or more ranks
        // first the verses holding it, typing errors allowed, words in the order typed first. The
        // word ranking above stays for verses of equal phrase score and for single words.
        if (words.Count >= 2)
        {
            var phrase = PhraseMatcher.ParseQuery(string.Join(' ', words));
            if (phrase.Words.Count >= 2)
            {
                hits = hits
                    .Select((hit, order) => (Hit: hit, Order: order, Score: Math.Round(PhraseMatcher.Find(phrase, hit.Result.Text)?.Score ?? 0, 2)))
                    .OrderByDescending(item => item.Score)
                    .ThenBy(item => item.Order)
                    .Select(item => item.Hit)
                    .ToList();
            }
        }

        return new SmartBibleSearchResponse(
            query,
            scope,
            scopeFromQuery,
            widened,
            hits,
            ranked.HighlightStems,
            ranked.UnknownWords,
            BuildDidYouMean(request.Text, ranked.Corrections),
            stopwatch.Elapsed,
            UsedIndex: true)
        {
            RankTime = rankTime
        };
    }

    /// <summary>Verse ids of a chapter that contain every word of <paramref name="findText"/>.</summary>
    public async Task<(IReadOnlyList<int> VerseNumbers, IReadOnlyList<string> Stems)> FindInChapterAsync(
        int translationId,
        int bookOrder,
        int chapter,
        string findText,
        CancellationToken cancellationToken = default)
    {
        var words = BibleTextNormalizer.Tokenize(findText).Select(token => token.Stem).Distinct().ToList();
        if (words.Count == 0)
        {
            return ([], []);
        }

        await index.EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        var verses = index.ChapterVerses(translationId, bookOrder, chapter);
        var matchedStems = new HashSet<string>(StringComparer.Ordinal);
        var numbers = new List<int>();
        foreach (var verse in verses)
        {
            var stems = verse.Stems.Split(' ');
            var all = true;
            foreach (var word in words)
            {
                var found = stems.Where(stem => stem.StartsWith(word, StringComparison.Ordinal)).ToList();
                if (found.Count == 0)
                {
                    all = false;
                    break;
                }

                foreach (var stem in found)
                {
                    matchedStems.Add(stem);
                }
            }

            if (all)
            {
                numbers.Add(verse.Verse);
            }
        }

        return (numbers, matchedStems.ToList());
    }

    internal sealed record WordGroup(string Word, IReadOnlyList<string> Alternatives, string? ExactStem, bool IsStopWord, string? Correction);

    internal sealed record RankedHit(int VerseId, int Matched, int Exact, int Adjacent, double Bm25);

    internal sealed record RankOutcome(
        IReadOnlyList<RankedHit> Hits,
        int Searched,
        IReadOnlyList<string> HighlightStems,
        IReadOnlyList<string> UnknownWords,
        IReadOnlyDictionary<string, string> Corrections);

    internal static IReadOnlyList<WordGroup> BuildGroups(
        IReadOnlyList<string> foldedWords,
        IReadOnlyDictionary<string, BibleVocabularyEntry> vocabulary,
        bool isEnglish)
    {
        var groups = new List<WordGroup>();
        foreach (var word in foldedWords.Distinct(StringComparer.Ordinal))
        {
            var stem = BibleTextNormalizer.Stem(word);
            var isStop = StopWords.Contains(word);
            var alternatives = new List<string>();
            string? exact = null;
            string? correction = null;

            if (isEnglish && EnglishSynonyms.TryGetValue(word, out var synonyms))
            {
                alternatives.AddRange(synonyms.Where(vocabulary.ContainsKey));
                exact = alternatives.Count > 0 ? stem : null;
            }
            else if (vocabulary.ContainsKey(stem))
            {
                alternatives.Add(stem);
                exact = stem;
            }
            else if (vocabulary.ContainsKey(word))
            {
                alternatives.Add(word);
                exact = word;
            }
            else
            {
                var allowed = BibleTextNormalizer.AllowedTypos(stem.Length);
                var close = allowed == 0
                    ? []
                    : vocabulary.Values
                        .Where(entry => Math.Abs(entry.Stem.Length - stem.Length) <= allowed)
                        .Select(entry => (Entry: entry, Distance: BibleTextNormalizer.EditDistance(stem, entry.Stem, allowed)))
                        .Where(item => item.Distance <= allowed)
                        .OrderBy(item => item.Distance)
                        .ThenByDescending(item => item.Entry.DocumentCount)
                        .Take(6)
                        .ToList();
                var completions = stem.Length >= 4
                    ? vocabulary.Values
                        .Where(entry => entry.Stem.Length > stem.Length && entry.Stem.StartsWith(stem, StringComparison.Ordinal))
                        .OrderByDescending(entry => entry.DocumentCount)
                        .Take(6)
                        .ToList()
                    : [];

                alternatives.AddRange(close.Select(item => item.Entry.Stem));
                alternatives.AddRange(completions.Select(entry => entry.Stem));
                var best = close.Count > 0
                    ? close[0].Entry
                    : completions.FirstOrDefault();
                correction = best?.Surface;
            }

            groups.Add(new WordGroup(word, alternatives.Distinct(StringComparer.Ordinal).ToList(), exact, isStop, correction));
        }

        return groups;
    }

    private RankOutcome Rank(
        IReadOnlyList<string> words,
        IReadOnlyDictionary<string, BibleVocabularyEntry> vocabulary,
        bool isEnglish,
        BibleSearchScope scope,
        int translationId,
        int maxResults,
        CancellationToken cancellationToken)
    {
        var groups = BuildGroups(words, vocabulary, isEnglish);
        var searchable = groups.Where(group => group.Alternatives.Count > 0 && !group.IsStopWord).ToList();
        if (searchable.Count == 0)
        {
            searchable = groups.Where(group => group.Alternatives.Count > 0).ToList();
        }

        var unknown = groups.Where(group => group.Alternatives.Count == 0 || group.ExactStem is null)
            .Where(group => !group.IsStopWord)
            .Select(group => group.Word)
            .ToList();
        var corrections = groups
            .Where(group => group.Correction is not null)
            .ToDictionary(group => group.Word, group => group.Correction!, StringComparer.Ordinal);
        var highlight = searchable.SelectMany(group => group.Alternatives).Distinct(StringComparer.Ordinal).ToList();
        if (searchable.Count == 0)
        {
            return new RankOutcome([], 0, highlight, unknown, corrections);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var candidates = new Dictionary<int, BibleIndexHit>();
        void Collect(IEnumerable<WordGroup> part, string joiner, int limit)
        {
            var list = part.ToList();
            if (list.Count == 0)
            {
                return;
            }

            var match = string.Join(joiner, list.Select(group => "(" + string.Join(" OR ", group.Alternatives.Select(Quote)) + ")"));
            foreach (var hit in index.Match(translationId, match, scope, limit))
            {
                candidates.TryAdd(hit.VerseId, hit);
            }
        }

        // Every word together first, then every word but one, so verses that miss a word still come
        // next; only then rarer single words. Skipping lone very common words ("Lord", "Mungu")
        // keeps each search well under 300 ms.
        if (searchable.Count > 1)
        {
            Collect(searchable, " AND ", 400);
        }

        if (searchable.Count is >= 3 and <= 6 && candidates.Count < maxResults)
        {
            for (var skip = 0; skip < searchable.Count; skip++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Collect(searchable.Where((_, position) => position != skip), " AND ", 200);
            }
        }

        if (candidates.Count < maxResults)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rare = searchable
                .Where(group => group.Alternatives.Sum(stem => vocabulary.TryGetValue(stem, out var entry) ? entry.DocumentCount : 0) <= CommonWordDocumentCount)
                .ToList();
            Collect(rare.Count > 0 ? rare : searchable, " OR ", 500);
        }

        var stopStems = groups.Where(group => group.IsStopWord).SelectMany(group => group.Alternatives).ToHashSet(StringComparer.Ordinal);
        var ranked = new List<RankedHit>(candidates.Count);
        foreach (var hit in candidates.Values)
        {
            var stems = hit.Stems.Split(' ');
            var stemSet = stems.ToHashSet(StringComparer.Ordinal);
            var matched = 0;
            var exact = 0;
            foreach (var group in searchable)
            {
                if (group.Alternatives.Any(stemSet.Contains))
                {
                    matched++;
                    if (group.ExactStem is not null)
                    {
                        exact++;
                    }
                }
            }

            ranked.Add(new RankedHit(hit.VerseId, matched, exact, CountAdjacentPairs(stems, groups, stopStems), hit.Bm25));
        }

        var ordered = ranked
            .OrderByDescending(hit => hit.Matched)
            .ThenByDescending(hit => hit.Exact)
            .ThenByDescending(hit => hit.Adjacent)
            .ThenBy(hit => hit.Bm25)
            .ThenBy(hit => hit.VerseId)
            .Take(Math.Clamp(maxResults, 1, 500))
            .ToList();
        return new RankOutcome(ordered, searchable.Count, highlight, unknown, corrections);
    }

    /// <summary>How many neighbouring typed words also stand side by side in the verse.</summary>
    private static int CountAdjacentPairs(string[] stems, IReadOnlyList<WordGroup> groups, HashSet<string> stopStems)
    {
        if (groups.Count < 2)
        {
            return 0;
        }

        var count = 0;
        for (var g = 0; g + 1 < groups.Count; g++)
        {
            var first = groups[g].Alternatives;
            var second = groups[g + 1].Alternatives;
            if (first.Count == 0 || second.Count == 0)
            {
                continue;
            }

            for (var i = 0; i + 1 < stems.Length; i++)
            {
                if (first.Contains(stems[i]) && second.Contains(stems[i + 1]))
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }

    private async Task<Dictionary<int, BibleSearchResult>> LoadResultsAsync(IReadOnlyList<int> verseIds, CancellationToken cancellationToken)
    {
        if (verseIds.Count == 0)
        {
            return [];
        }

        var rows = await dbContext.BibleVerses
            .AsNoTracking()
            .Where(verse => verseIds.Contains(verse.Id))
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
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.ToDictionary(row => row.VerseId);
    }

    /// <summary>The typed text with each unknown word replaced by the closest Bible word, or null.</summary>
    internal static string? BuildDidYouMean(string text, IReadOnlyDictionary<string, string> corrections)
    {
        if (corrections.Count == 0)
        {
            return null;
        }

        var tokens = BibleTextNormalizer.Tokenize(text);
        var builder = new System.Text.StringBuilder(text);
        var changed = false;
        for (var i = tokens.Count - 1; i >= 0; i--)
        {
            var token = tokens[i];
            if (corrections.TryGetValue(token.Folded, out var replacement) &&
                !string.Equals(BibleTextNormalizer.Fold(replacement), token.Folded, StringComparison.Ordinal))
            {
                builder.Remove(token.Start, token.Length).Insert(token.Start, replacement);
                changed = true;
            }
        }

        return changed ? builder.ToString() : null;
    }

    private static string Quote(string stem) => "\"" + stem.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

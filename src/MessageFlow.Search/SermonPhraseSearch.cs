using System.Data;
using System.Data.Common;
using MessageFlow.Data;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Search;

/// <summary>A sermon (or Brother Frank publication) holding the phrase, best first.</summary>
/// <param name="Paragraphs">Every paragraph of the sermon holding the phrase, best first.</param>
public sealed record SermonPhraseHit(
    int SermonId,
    string Title,
    string SermonCode,
    int Year,
    string? Date,
    int AuthorId,
    string Language,
    double Score,
    bool Exact,
    IReadOnlyList<SermonPhraseParagraph> Paragraphs,
    string AuthorDisplayName = "",
    string SourceDisplayName = "",
    string SourceType = "",
    string ContentType = "",
    string SourceFilePath = "")
{
    public int Hits => Paragraphs.Count;

    /// <summary>The rows of the result lists: sermon after sermon, its best paragraph first, the excerpt as preview.</summary>
    public static IReadOnlyList<SearchResult> ToSearchResults(IEnumerable<SermonPhraseHit> hits) =>
        hits.SelectMany(hit => hit.Paragraphs.Select(paragraph => new SearchResult(
                hit.SermonId, paragraph.ParagraphId, hit.Title, hit.SermonCode, hit.Year, paragraph.ParagraphNumber,
                paragraph.Excerpt, paragraph.Text, hit.SourceFilePath, paragraph.PageNumber,
                hit.AuthorDisplayName, hit.SourceDisplayName, hit.SourceType, hit.ContentType, hit.Language)))
            .ToList();
}

/// <param name="Excerpt">A short piece of the paragraph around the phrase.</param>
/// <param name="HighlightStart">Start of the phrase in <paramref name="Excerpt"/>.</param>
public sealed record SermonPhraseParagraph(
    int ParagraphId,
    int ParagraphNumber,
    string Text,
    double Score,
    int MatchStart,
    int MatchLength,
    string Excerpt,
    int HighlightStart,
    int HighlightLength,
    int? PageNumber);

/// <summary>
/// 1.0.13 phase 3, level 1: a phrase heard in church → the sermons holding it, best first
/// (words in the order typed first), with the number of paragraphs found and an excerpt where only
/// the phrase is highlighted. Typing errors, missing words, accents and numbers in words or digits
/// are allowed. Brother Branham (author 1) and Brother Frank (author 3) are searched separately
/// when an author is given. Read-only.
/// </summary>
public sealed class SermonPhraseSearch(MessageFlowDbContext dbContext)
{
    private const int StrictCandidateLimit = 6000;
    private const int RelaxedCandidateLimit = 3000;
    private const int MaxVariants = 12;

    private static readonly HashSet<string> CommonWords = new(StringComparer.Ordinal)
    {
        // English
        "the", "a", "an", "and", "of", "to", "in", "is", "it", "that", "he", "i", "you", "we", "was", "for", "on", "be", "his", "with", "this", "they", "but", "not", "are", "at", "as", "all", "there",
        // French
        "le", "la", "les", "de", "des", "du", "et", "un", "une", "il", "je", "vous", "nous", "est", "que", "qui", "a", "en", "ce", "l", "d", "qu", "n", "s", "c", "j", "ne", "pas", "se", "sur", "dans", "pour", "au", "aux",
        // Swahili
        "na", "ya", "wa", "kwa", "ni", "za", "la", "katika", "hii", "huo", "hiyo", "yeye", "mimi", "sisi", "kama", "lakini"
    };

    public async Task<IReadOnlyList<SermonPhraseHit>> SearchAsync(
        string phrase,
        int? authorId = null,
        string? language = null,
        IReadOnlyList<int>? contentSourceIds = null,
        int? year = null,
        int maxSermons = 60,
        CancellationToken cancellationToken = default)
    {
        var query = PhraseMatcher.ParseQuery(phrase);
        if (query.IsEmpty)
        {
            return [];
        }

        var connection = dbContext.Database.GetDbConnection();
        var close = connection.State == ConnectionState.Closed;
        if (close)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            var words = await ExpandAsync(connection, query, cancellationToken);
            if (words.Count == 0)
            {
                return [];
            }

            var candidates = new Dictionary<int, Candidate>();
            // 1.0.14: the phrase itself first, so common words can never push it out of the limit.
            var phraseWords = PhraseMatcher.RawWords(phrase);
            if (phraseWords.Count > 0)
            {
                await ReadCandidatesAsync(connection, "SearchText : " + Quote(string.Join(" ", phraseWords)), ranked: false, StrictCandidateLimit, authorId, language, contentSourceIds, year, candidates, cancellationToken);
            }

            var strict = string.Join(" AND ", words.Select(word => word.Expression));
            await ReadCandidatesAsync(connection, strict, ranked: false, StrictCandidateLimit, authorId, language, contentSourceIds, year, candidates, cancellationToken);
            if (words.Count >= 2)
            {
                // A word or two may be missing or wrong beyond repair: any word, rarest first.
                var relaxed = string.Join(" OR ", words.Select(word => word.Expression));
                await ReadCandidatesAsync(connection, relaxed, ranked: true, RelaxedCandidateLimit, authorId, language, contentSourceIds, year, candidates, cancellationToken);
            }

            var bySermon = new Dictionary<int, List<SermonPhraseParagraph>>();
            foreach (var candidate in candidates.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var match = PhraseMatcher.Find(query, candidate.Text);
                if (match is null)
                {
                    continue;
                }

                var (excerpt, highlightStart) = Excerpt(candidate.Text, match.Start, match.Length);
                var paragraph = new SermonPhraseParagraph(
                    candidate.ParagraphId, candidate.ParagraphNumber, candidate.Text, match.Score,
                    match.Start, match.Length, excerpt, highlightStart, match.Length, candidate.PageNumber);
                (bySermon.TryGetValue(candidate.SermonId, out var list) ? list : bySermon[candidate.SermonId] = []).Add(paragraph);
            }

            if (bySermon.Count == 0)
            {
                return [];
            }

            var ranked = bySermon
                .Select(pair =>
                {
                    var paragraphs = pair.Value
                        .OrderByDescending(paragraph => paragraph.Score)
                        .ThenBy(paragraph => paragraph.ParagraphNumber)
                        .ToList();
                    var best = paragraphs[0].Score;
                    var exactCount = paragraphs.Count(paragraph => paragraph.Score >= best - 1e-9);
                    // The best paragraph decides; more paragraphs with the phrase only break ties.
                    var score = best + 0.01 * Math.Min(5, Math.Log2(1 + exactCount));
                    return (SermonId: pair.Key, Score: score, Paragraphs: paragraphs);
                })
                .OrderByDescending(item => item.Score)
                .ThenByDescending(item => item.Paragraphs.Count)
                .Take(maxSermons)
                .ToList();

            var sermons = await LoadSermonsAsync(connection, ranked.Select(item => item.SermonId).ToList(), cancellationToken);
            return ranked
                .Where(item => sermons.ContainsKey(item.SermonId))
                .Select(item =>
                {
                    var sermon = sermons[item.SermonId];
                    var exact = PhraseMatcher.Find(query, item.Paragraphs[0].Text)?.Exact == true;
                    return new SermonPhraseHit(item.SermonId, sermon.Title, sermon.Code, sermon.Year, sermon.Date, sermon.AuthorId, sermon.Language, item.Score, exact, item.Paragraphs,
                        sermon.AuthorDisplayName, sermon.SourceDisplayName, sermon.SourceType, sermon.ContentType, sermon.SourceFilePath);
                })
                .ToList();
        }
        finally
        {
            if (close)
            {
                await connection.CloseAsync();
            }
        }
    }

    /// <summary>
    /// Level 2, inside an open sermon: a paragraph number goes to that paragraph; a phrase gives
    /// the paragraphs holding it, in the order of the sermon.
    /// </summary>
    public static SermonFindResult FindInSermon(IReadOnlyList<(int Number, string Text)> paragraphs, string? typed)
    {
        var text = typed?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return new SermonFindResult(null, []);
        }

        var numberText = text.TrimStart('§', '#').Trim();
        if (numberText.Length is > 0 and <= 4 && numberText.All(char.IsDigit))
        {
            var number = int.Parse(numberText);
            return new SermonFindResult(paragraphs.Any(paragraph => paragraph.Number == number) ? number : null, []);
        }

        var query = PhraseMatcher.ParseQuery(text);
        var found = new List<(SermonFindParagraph Paragraph, PhraseMatcher.Match Match)>();
        foreach (var (number, paragraphText) in paragraphs)
        {
            var match = PhraseMatcher.Find(query, paragraphText);
            if (match is not null)
            {
                found.Add((new SermonFindParagraph(number, match.Score, match.Start, match.Length), match));
            }
        }

        if (found.Count == 0)
        {
            return new SermonFindResult(null, []);
        }

        // Only the paragraphs as good as the best kind of match: the exact phrase hides the
        // paragraphs where its words are merely scattered, and the words spelled as typed hide
        // the words that only look like them (1.0.14).
        if (found.Any(item => item.Match.Exact))
        {
            found.RemoveAll(item => !item.Match.Exact);
        }
        else if (found.Any(item => item.Match.Found == query.Words.Count && item.Match.SpellingErrors == 0))
        {
            found.RemoveAll(item => item.Match.Found < query.Words.Count || item.Match.SpellingErrors > 0);
        }

        var best = found.Max(item => item.Paragraph.Score);
        var cut = best >= 0.95 ? 0.9 : best - 0.15;
        return new SermonFindResult(null, found.Select(item => item.Paragraph).Where(paragraph => paragraph.Score >= cut).OrderBy(paragraph => paragraph.Number).ToList());
    }

    private sealed record Candidate(int ParagraphId, int SermonId, int ParagraphNumber, string Text, int? PageNumber);

    private sealed record ExpandedWord(string Folded, string Expression);

    /// <summary>
    /// Each word of the phrase as an FTS expression: the word itself and the words of the library
    /// one typing error away (two for long words); the last word may still be being typed.
    /// Common words are left to the managed check when the phrase has other words.
    /// </summary>
    private static async Task<List<ExpandedWord>> ExpandAsync(DbConnection connection, PhraseMatcher.Query query, CancellationToken cancellationToken)
    {
        await using (var create = connection.CreateCommand())
        {
            create.CommandText = "CREATE VIRTUAL TABLE IF NOT EXISTS temp.SermonPhraseVocabulary USING fts5vocab(main, 'SermonParagraphsFts', 'row');";
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        var words = query.Words.Where(word => word.Number is null && word.Folded.Length >= 2).ToList();
        var meaningful = words.Where(word => !CommonWords.Contains(word.Folded)).ToList();
        if (meaningful.Count > 0)
        {
            words = meaningful;
        }

        var lastTyped = query.Words.Count > 0 ? query.Words[^1].Folded : string.Empty;
        var expanded = new List<ExpandedWord>();
        foreach (var word in words.DistinctBy(word => word.Folded))
        {
            var variants = new List<(string Term, long Docs)>();
            foreach (var prefix in Prefixes(word.Folded))
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT term, doc FROM temp.SermonPhraseVocabulary WHERE term >= $from AND term < $to AND length(term) BETWEEN $min AND $max";
                Add(command, "$from", prefix);
                Add(command, "$to", prefix + "￿");
                Add(command, "$min", Math.Max(1, word.Folded.Length - 2));
                Add(command, "$max", word.Folded.Length + 2);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var term = reader.GetString(0);
                    if (PhraseMatcher.WordDistance(query, word.Folded, term) >= 0)
                    {
                        variants.Add((term, reader.GetInt64(1)));
                    }
                }
            }

            var terms = variants
                .DistinctBy(variant => variant.Term)
                .OrderBy(variant => PhraseMatcher.WordDistance(query, word.Folded, variant.Term))
                .ThenByDescending(variant => variant.Docs)
                .Take(MaxVariants)
                .Select(variant => Quote(variant.Term))
                .ToList();
            if (word.Folded == lastTyped && word.Folded.Length >= 3)
            {
                terms.Add(Quote(word.Folded) + "*");
            }

            if (terms.Count == 0)
            {
                continue; // no word of the library is close: the managed check decides
            }

            expanded.Add(new ExpandedWord(word.Folded, "SearchText : (" + string.Join(" OR ", terms) + ")"));
        }

        return expanded;
    }

    /// <summary>The vocabulary ranges to look in: the first two letters, and with those two swapped.</summary>
    private static IEnumerable<string> Prefixes(string folded)
    {
        if (folded.Length < 2)
        {
            yield return folded;
            yield break;
        }

        yield return folded[..2];
        if (folded.Length >= 4 && folded[0] != folded[1])
        {
            yield return new string([folded[1], folded[0]]);
        }
    }

    private static async Task ReadCandidatesAsync(
        DbConnection connection,
        string match,
        bool ranked,
        int limit,
        int? authorId,
        string? language,
        IReadOnlyList<int>? contentSourceIds,
        int? year,
        Dictionary<int, Candidate> candidates,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        var scope = new List<string> { "COALESCE(s.ContentType, '') <> 'NeedsReview'" };
        if (authorId is not null)
        {
            scope.Add("s.AuthorId = $author");
            Add(command, "$author", authorId.Value);
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            scope.Add("s.Language = $language");
            Add(command, "$language", language);
        }

        if (year is not null)
        {
            scope.Add("s.Year = $year");
            Add(command, "$year", year.Value);
        }

        if (contentSourceIds is { Count: > 0 })
        {
            var names = contentSourceIds.Select((id, index) =>
            {
                Add(command, $"$source{index}", id);
                return $"$source{index}";
            });
            scope.Add($"s.ContentSourceId IN ({string.Join(", ", names)})");
        }

        // Ranked (any word): the best-ranked rows of the whole index first, then the scope; the
        // scope's own sermons dominate because the words typed are in its language.
        var from = ranked
            ? "(SELECT rowid AS Id FROM SermonParagraphsFts WHERE SermonParagraphsFts MATCH $match ORDER BY rank LIMIT $inner) c"
            : "(SELECT rowid AS Id FROM SermonParagraphsFts WHERE SermonParagraphsFts MATCH $match) c";
        command.CommandText = $"""
            SELECT p.Id, p.SermonId, p.ParagraphNumber, p.Text, p.PageNumber
            FROM {from}
            JOIN SermonParagraphs p ON p.Id = c.Id
            JOIN Sermons s ON s.Id = p.SermonId
            WHERE {string.Join(" AND ", scope)}
            LIMIT $limit
            """;
        Add(command, "$match", match);
        Add(command, "$inner", limit * 4);
        Add(command, "$limit", limit);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = reader.GetInt32(0);
            if (!candidates.ContainsKey(id))
            {
                candidates[id] = new Candidate(id, reader.GetInt32(1), reader.GetInt32(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetInt32(4));
            }
        }
    }

    private sealed record SermonRow(string Title, string Code, int Year, string? Date, int AuthorId, string Language,
        string AuthorDisplayName, string SourceDisplayName, string SourceType, string ContentType, string SourceFilePath);

    private static async Task<Dictionary<int, SermonRow>> LoadSermonsAsync(DbConnection connection, IReadOnlyList<int> ids, CancellationToken cancellationToken)
    {
        var rows = new Dictionary<int, SermonRow>();
        if (ids.Count == 0)
        {
            return rows;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT s.Id, s.Title, s.SermonCode, s.Year, s.Date, s.AuthorId, COALESCE(s.Language, ''),
                   COALESCE(a.DisplayName, a.FullName, ''), COALESCE(cs.DisplayName, ''), COALESCE(cs.SourceType, ''),
                   COALESCE(s.ContentType, cs.SourceType, ''), s.SourceFilePath
            FROM Sermons s
            LEFT JOIN Authors a ON a.Id = s.AuthorId
            LEFT JOIN ContentSources cs ON cs.Id = s.ContentSourceId
            WHERE s.Id IN ({string.Join(", ", ids)})
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows[reader.GetInt32(0)] = new SermonRow(reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetInt32(5), reader.GetString(6),
                reader.GetString(7), reader.GetString(8), reader.GetString(9), reader.GetString(10), reader.GetString(11));
        }

        return rows;
    }

    /// <summary>About 200 characters around the phrase, cut at word boundaries; the text itself is not changed.</summary>
    public static (string Excerpt, int HighlightStart) Excerpt(string text, int start, int length, int context = 90)
    {
        var from = Math.Max(0, start - context);
        var to = Math.Min(text.Length, start + length + context);
        while (from > 0 && !char.IsWhiteSpace(text[from - 1]))
        {
            from--;
        }

        while (to < text.Length && !char.IsWhiteSpace(text[to]))
        {
            to++;
        }

        var prefix = from > 0 ? "… " : string.Empty;
        var suffix = to < text.Length ? " …" : string.Empty;
        return (prefix + text[from..to] + suffix, prefix.Length + start - from);
    }

    private static string Quote(string term) => "\"" + term.Replace("\"", "\"\"") + "\"";

    private static void Add(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

/// <param name="GoToParagraph">The paragraph number typed, when the sermon has it.</param>
/// <param name="Paragraphs">The paragraphs holding the phrase, in the order of the sermon.</param>
public sealed record SermonFindResult(int? GoToParagraph, IReadOnlyList<SermonFindParagraph> Paragraphs);

public sealed record SermonFindParagraph(int Number, double Score, int MatchStart, int MatchLength);

using System.Globalization;
using System.Text.RegularExpressions;

namespace MessageFlow.Search;

/// <summary>One document of the library as the sermon finder sees it: metadata only, never text.</summary>
/// <param name="Author">"branham", "frank" or "" for any other author.</param>
public sealed record SermonCatalogEntry(
    int SermonId,
    string Title,
    string Code,
    int Year,
    DateTime? Date,
    string? Location,
    string Language,
    string Author,
    int? ContentSourceId);

/// <summary>Why a document was found, best reason first.</summary>
public enum SermonMatchKind
{
    Code,
    Date,
    Title,
    Place,
    Year
}

public sealed record SermonCatalogMatch(SermonCatalogEntry Entry, double Score, SermonMatchKind Kind);

/// <summary>
/// Finds a sermon the way an operator remembers it: by its title (even misspelt, in any order,
/// without accents or apostrophes), its date in any common form, its code (65-1128M, FRN65-1128M,
/// 651128) or the place it was preached. Works on metadata held in memory (about 3,000 rows),
/// so a search costs a few milliseconds and never reads paragraph text.
/// </summary>
public static partial class SermonFinder
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        // English
        "the", "of", "a", "an", "and", "in", "on", "to", "is", "for", "at", "by", "with", "from",
        // French
        "le", "la", "les", "l", "de", "des", "du", "d", "un", "une", "et", "en", "au", "aux", "est", "dans",
        "pour", "par", "sur", "que", "qui", "ce", "se", "s", "n", "ne", "il",
        // Swahili
        "ya", "wa", "la", "za", "na", "kwa", "cha", "vya", "katika", "juu", "kwenye"
    };

    private static readonly Dictionary<string, int> Months = BuildMonths();

    /// <summary>Search forms of each title and place, worked out once per loaded catalog.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<SermonCatalogEntry>, PreparedEntry[]> Prepared = new();

    private sealed record PreparedEntry(string[] Title, string[] TitleStems, string[] Place, string[] PlaceStems, string Joined, string CodeKey);

    private static PreparedEntry[] Prepare(IReadOnlyList<SermonCatalogEntry> catalog) =>
        catalog.Select(entry =>
        {
            var title = BibleTextNormalizer.Tokenize(entry.Title).Select(token => token.Folded).ToArray();
            var place = BibleTextNormalizer.Tokenize(entry.Location).Select(token => token.Folded).ToArray();
            return new PreparedEntry(
                title,
                title.Select(BibleTextNormalizer.Stem).ToArray(),
                place,
                place.Select(BibleTextNormalizer.Stem).ToArray(),
                string.Concat(title),
                CodeKey(entry.Code));
        }).ToArray();

    /// <summary>
    /// Ranks <paramref name="catalog"/> for <paramref name="query"/>. Only documents in
    /// <paramref name="language"/> are returned unless it is null (all languages); only
    /// <paramref name="author"/> ("branham" / "frank") when it is given.
    /// </summary>
    public static IReadOnlyList<SermonCatalogMatch> Find(
        IReadOnlyList<SermonCatalogEntry> catalog,
        string? query,
        string? language,
        string? author = null,
        int maxResults = 30,
        Func<SermonCatalogEntry, bool>? filter = null)
    {
        if (string.IsNullOrWhiteSpace(query) || catalog.Count == 0)
        {
            return [];
        }

        var parsed = Parse(query);
        if (parsed.Author is not null && author is null)
        {
            author = parsed.Author;
        }

        if (parsed.IsEmpty)
        {
            return [];
        }

        var prepared = Prepared.GetValue(catalog, Prepare);
        var matches = new List<SermonCatalogMatch>();
        for (var index = 0; index < catalog.Count; index++)
        {
            var entry = catalog[index];
            if (language is not null && !string.Equals(entry.Language, language, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (author is not null && !string.Equals(entry.Author, author, StringComparison.Ordinal))
            {
                continue;
            }

            if (filter is not null && !filter(entry))
            {
                continue;
            }

            var match = Score(entry, prepared[index], parsed);
            if (match is not null)
            {
                matches.Add(match);
            }
        }

        return matches
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Entry.Date ?? new DateTime(match.Entry.Year == 0 ? 9999 : match.Entry.Year, 1, 1))
            .ThenBy(match => match.Entry.Title, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(1, maxResults))
            .ToList();
    }

    /// <summary>Upper-case letters and digits only: "FRN65-1128M" and "frn 65 1128 m" meet.</summary>
    public static string CodeKey(string? code) =>
        string.Concat((code ?? string.Empty).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    internal sealed record ParsedQuery(
        IReadOnlyList<string> Words,
        string CodeKey,
        DateOnly? ExactDate,
        (int Year, int Month)? MonthYear,
        int? Year,
        string? Author,
        bool LooksLikeCode)
    {
        public bool IsEmpty => Words.Count == 0 && ExactDate is null && MonthYear is null && Year is null && !LooksLikeCode;
    }

    internal static ParsedQuery Parse(string query)
    {
        var trimmed = query.Trim();
        var codeKey = CodeKey(trimmed);

        // A code is a run of digits with optional letters around it and no spaces between words:
        // 65-1128M, FRN65-1128M, SWA63-0323, 651128, EF-2019-06-01-KREFELD.
        var looksLikeCode = CodeLikeRegex().IsMatch(trimmed) && codeKey.Count(char.IsDigit) >= 4;

        DateOnly? exactDate = null;
        (int, int)? monthYear = null;
        int? year = null;
        var rest = trimmed;

        if (TryParseNumericDate(trimmed, out var numeric, out var consumed))
        {
            exactDate = numeric;
            rest = rest.Replace(consumed, " ", StringComparison.Ordinal);
        }

        var tokens = BibleTextNormalizer.Tokenize(rest).Select(token => token.Folded).ToList();

        if (exactDate is null)
        {
            // "28 novembre 1965", "November 28, 1965", "Novemba 1965", "novembre 65".
            for (var index = 0; index < tokens.Count; index++)
            {
                if (!Months.TryGetValue(tokens[index], out var month))
                {
                    continue;
                }

                int? day = null;
                int? foundYear = null;
                var used = new List<int> { index };
                foreach (var neighbour in new[] { index - 1, index + 1, index + 2 })
                {
                    if (neighbour < 0 || neighbour >= tokens.Count || !int.TryParse(tokens[neighbour], out var value))
                    {
                        continue;
                    }

                    if (tokens[neighbour].Length == 4 && value is >= 1900 and <= 2100 && foundYear is null)
                    {
                        foundYear = value;
                        used.Add(neighbour);
                    }
                    else if (tokens[neighbour].Length == 2 && neighbour > index && foundYear is null && day is not null)
                    {
                        foundYear = 1900 + value;
                        used.Add(neighbour);
                    }
                    else if (value is >= 1 and <= 31 && day is null)
                    {
                        day = value;
                        used.Add(neighbour);
                    }
                }

                if (foundYear is null && day is not null && index + 1 < tokens.Count && tokens[index + 1].Length == 2 &&
                    int.TryParse(tokens[index + 1], out var shortYear) && !used.Contains(index + 1))
                {
                    foundYear = 1900 + shortYear;
                    used.Add(index + 1);
                }

                if (foundYear is not null)
                {
                    if (day is not null && IsValidDate(foundYear.Value, month, day.Value))
                    {
                        exactDate = new DateOnly(foundYear.Value, month, day.Value);
                    }
                    else
                    {
                        monthYear = (foundYear.Value, month);
                    }

                    tokens = tokens.Where((_, position) => !used.Contains(position)).ToList();
                }

                break;
            }
        }

        // A lone four-digit year narrows the search ("Jezebel 1961").
        var remaining = new List<string>();
        foreach (var token in tokens)
        {
            if (token.Length == 4 && int.TryParse(token, out var value) && value is >= 1900 and <= 2100 && year is null && exactDate is null && monthYear is null)
            {
                year = value;
                continue;
            }

            remaining.Add(token);
        }

        string? author = null;
        if (remaining.Count > 1 || exactDate is not null || monthYear is not null || year is not null)
        {
            if (remaining.Remove("branham"))
            {
                author = "branham";
            }
            else if (remaining.Remove("frank"))
            {
                author = "frank";
            }

            remaining.RemoveAll(word => word is "brother" or "frere" or "ndugu" or "william" or "ewald");
        }

        var meaningful = remaining.Where(word => !StopWords.Contains(word)).ToList();
        var words = meaningful.Count > 0 ? meaningful : remaining;
        return new ParsedQuery(words, codeKey, exactDate, monthYear, year, author, looksLikeCode);
    }

    private static SermonCatalogMatch? Score(SermonCatalogEntry entry, PreparedEntry words, ParsedQuery query)
    {
        var entryDate = entry.Date is { } date ? DateOnly.FromDateTime(date) : (DateOnly?)null;

        // Date and year parts must agree when the operator typed them.
        if (query.ExactDate is { } wanted && entryDate != wanted)
        {
            // A code such as 65-1128 is also read as a date; let the code test decide below.
            if (!query.LooksLikeCode)
            {
                return null;
            }
        }

        if (query.MonthYear is { } monthYear && (entryDate is null || entryDate.Value.Year != monthYear.Year || entryDate.Value.Month != monthYear.Month))
        {
            return null;
        }

        if (query.Year is { } year && entry.Year != year)
        {
            return null;
        }

        var codeKey = words.CodeKey;
        if (query.LooksLikeCode && query.CodeKey.Length >= 4)
        {
            if (codeKey == query.CodeKey)
            {
                return new SermonCatalogMatch(entry, 10, SermonMatchKind.Code);
            }

            // "65-1128M" finds FRN65-1128M and SWA65-1128M; "651128" finds 65-1128M and 65-1128E.
            var index = codeKey.IndexOf(query.CodeKey, StringComparison.Ordinal);
            if (index >= 0)
            {
                var tail = codeKey.Length - index - query.CodeKey.Length;
                return new SermonCatalogMatch(entry, 9 - Math.Min(index, 3) * 0.1 - Math.Min(tail, 3) * 0.1, SermonMatchKind.Code);
            }

            if (query.ExactDate is { } codeDate && entryDate == codeDate)
            {
                return new SermonCatalogMatch(entry, 7.5, SermonMatchKind.Date);
            }

            if (query.Words.Count == 0 || query.ExactDate is not null)
            {
                return null;
            }
        }

        var dated = query.ExactDate is not null || query.MonthYear is not null || query.Year is not null;
        if (query.Words.Count == 0)
        {
            if (!dated)
            {
                return null;
            }

            var dateScore = query.ExactDate is not null ? 8 : query.MonthYear is not null ? 6 : 4;
            return new SermonCatalogMatch(entry, dateScore, query.Year is not null && query.ExactDate is null && query.MonthYear is null ? SermonMatchKind.Year : SermonMatchKind.Date);
        }

        var titleTokens = words.Title;
        var placeTokens = words.Place;
        var joinedTitle = words.Joined;

        double total = 0;
        var matched = 0;
        var placeOnly = true;
        var positions = new List<int>();
        foreach (var word in query.Words)
        {
            var (titleScore, position) = BestWordScore(word, titleTokens, words.TitleStems);
            if (titleScore < 0.6 && word.Length >= 6 && joinedTitle.Contains(word, StringComparison.Ordinal))
            {
                titleScore = 0.8; // l'accomplissement typed as "laccomplissement"
            }

            var (placeScore, _) = BestWordScore(word, placeTokens, words.PlaceStems);
            placeScore *= 0.9;
            var best = Math.Max(titleScore, placeScore);
            if (best <= 0)
            {
                continue;
            }

            matched++;
            total += best;
            if (titleScore >= placeScore)
            {
                placeOnly = false;
                positions.Add(position);
            }
        }

        var needed = query.Words.Count <= 2 ? query.Words.Count : query.Words.Count - 1;
        if (matched < needed)
        {
            return null;
        }

        var score = total / query.Words.Count * 4; // 0..4

        // Words found in the same order as typed, and titles that start with the first word,
        // are what the operator most likely meant.
        if (positions.Count > 1 && positions.SequenceEqual(positions.OrderBy(position => position)))
        {
            score += 0.4;
        }

        if (positions.Count > 0 && positions[0] == 0)
        {
            score += 0.3;
        }

        // Shorter titles are a closer fit for the same words.
        var meaningfulTitleWords = Math.Max(1, titleTokens.Count(token => !StopWords.Contains(token)));
        score += 0.5 * Math.Min(1, (double)matched / meaningfulTitleWords);

        if (dated)
        {
            score += 2;
        }

        return new SermonCatalogMatch(entry, score, placeOnly ? SermonMatchKind.Place : SermonMatchKind.Title);
    }

    /// <summary>
    /// How well one typed word fits the best word of a title: exact 1, same stem 0.95, start of
    /// a longer word 0.85, one or two letters wrong 0.75 / 0.6.
    /// </summary>
    private static (double Score, int Position) BestWordScore(string word, IReadOnlyList<string> candidates, IReadOnlyList<string> stems)
    {
        var stem = BibleTextNormalizer.Stem(word);
        var allowed = word.Length >= 8 ? 2 : word.Length >= 4 ? 1 : 0;
        double best = 0;
        var bestPosition = -1;
        for (var position = 0; position < candidates.Count; position++)
        {
            var candidate = candidates[position];
            double score;
            if (candidate == word)
            {
                score = 1;
            }
            else if (stems[position] == stem)
            {
                score = 0.95;
            }
            else if (word.Length >= 3 && candidate.Length > word.Length && candidate.StartsWith(word, StringComparison.Ordinal))
            {
                score = 0.85;
            }
            else if (allowed > 0)
            {
                var distance = BibleTextNormalizer.EditDistance(word, candidate, allowed);
                if (distance > allowed && candidate.Length > word.Length)
                {
                    // Typed the start of a long word with a slip: "tesalonic" for "thessaloniciens".
                    distance = BibleTextNormalizer.PrefixEditDistance(word, candidate, allowed) + 1;
                }

                score = distance switch
                {
                    1 => 0.75,
                    2 when allowed >= 2 => 0.6,
                    _ => 0
                };
            }
            else
            {
                score = 0;
            }

            if (score > best)
            {
                best = score;
                bestPosition = position;
            }
        }

        return (best, bestPosition);
    }

    /// <summary>1965-11-28, 1965/11/28, 28/11/1965, 28.11.1965, 28-11-65 and Branham's 65-1128.</summary>
    private static bool TryParseNumericDate(string text, out DateOnly date, out string consumed)
    {
        date = default;
        consumed = string.Empty;

        var iso = IsoDateRegex().Match(text);
        if (iso.Success && TryDate(iso.Groups["y"].Value, iso.Groups["m"].Value, iso.Groups["d"].Value, out date))
        {
            consumed = iso.Value;
            return true;
        }

        var dayFirst = DayFirstDateRegex().Match(text);
        if (dayFirst.Success)
        {
            var yearText = dayFirst.Groups["y"].Value;
            if (yearText.Length == 2)
            {
                yearText = "19" + yearText;
            }

            if (TryDate(yearText, dayFirst.Groups["m"].Value, dayFirst.Groups["d"].Value, out date) ||
                TryDate(yearText, dayFirst.Groups["d"].Value, dayFirst.Groups["m"].Value, out date))
            {
                consumed = dayFirst.Value;
                return true;
            }
        }

        var branham = BranhamCodeDateRegex().Match(text);
        if (branham.Success && TryDate("19" + branham.Groups["y"].Value, branham.Groups["m"].Value, branham.Groups["d"].Value, out date))
        {
            consumed = branham.Value;
            return true;
        }

        return false;
    }

    private static bool TryDate(string year, string month, string day, out DateOnly date)
    {
        date = default;
        if (!int.TryParse(year, out var y) || !int.TryParse(month, out var m) || !int.TryParse(day, out var d) || !IsValidDate(y, m, d))
        {
            return false;
        }

        date = new DateOnly(y, m, d);
        return true;
    }

    private static bool IsValidDate(int year, int month, int day) =>
        year is >= 1900 and <= 2100 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);

    private static Dictionary<string, int> BuildMonths()
    {
        var months = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var culture in new[] { "en-US", "fr-FR" })
        {
            var info = CultureInfo.GetCultureInfo(culture).DateTimeFormat;
            for (var month = 1; month <= 12; month++)
            {
                months[BibleTextNormalizer.Fold(info.GetMonthName(month))] = month;
                months.TryAdd(BibleTextNormalizer.Fold(info.GetAbbreviatedMonthName(month).TrimEnd('.')), month);
            }
        }

        string[] swahili = ["januari", "februari", "machi", "aprili", "mei", "juni", "julai", "agosti", "septemba", "oktoba", "novemba", "desemba"];
        for (var month = 1; month <= 12; month++)
        {
            months[swahili[month - 1]] = month;
        }

        // Short forms clash with ordinary words ("mar", "may", "mai" are fine; "jun" too).
        months.Remove("");
        return months;
    }

    [GeneratedRegex(@"^[A-Za-z]{0,4}[\s\-]?\d{2,4}([\-\s./]?\d{2,4}){0,3}[A-Za-z]?([\-][A-Za-z0-9]+)*$")]
    private static partial Regex CodeLikeRegex();

    [GeneratedRegex(@"(?<!\d)(?<y>(19|20)\d{2})[\-/.](?<m>\d{1,2})[\-/.](?<d>\d{1,2})(?!\d)")]
    private static partial Regex IsoDateRegex();

    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})[\-/.](?<m>\d{1,2})[\-/.](?<y>\d{4}|\d{2})(?!\d)")]
    private static partial Regex DayFirstDateRegex();

    [GeneratedRegex(@"(?<![\d])(?<y>[4-6]\d)[\-\s]?(?<m>[01]\d)(?<d>[0-3]\d)(?![\d])")]
    private static partial Regex BranhamCodeDateRegex();
}



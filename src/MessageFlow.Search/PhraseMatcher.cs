using System.Globalization;
using System.Text;

namespace MessageFlow.Search;

/// <summary>
/// 1.0.13 phase 3: finds a phrase heard in church inside a paragraph, the way an operator types it:
/// approximate (a letter wrong, missing or swapped), with missing words, accents and case ignored,
/// numbers in words or digits ("nineteen sixty-three" = "1963", "trois" = "3"). Words in the order
/// typed score first. The match is the span from the first to the last word found, so only the
/// phrase itself is highlighted, never every occurrence of every word.
/// </summary>
public static class PhraseMatcher
{
    /// <summary>A word of a text: its folded form (lower case, no accents) and where it is in the original text.</summary>
    public readonly record struct Token(string Folded, int Start, int Length, long? Number = null);

    public sealed record Query(IReadOnlyList<Token> Words, string Text)
    {
        public bool IsEmpty => Words.Count == 0;

        /// <summary>1.0.14: typed between quotes: only the phrase itself, word for word.</summary>
        public bool ExactOnly { get; init; }

        /// <summary>
        /// 1.0.14: one short word alone ("king") has nothing around it to tell a typing error from
        /// another word ("kind", "sing"): it is searched as typed, or with an ending ("kings").
        /// </summary>
        public bool IsShortWord => Words is [{ Number: null, Folded.Length: < 6 }];

        /// <summary>How many words must be found: all of a short phrase, 60 % of a long one (a word or two missing).</summary>
        public int Required => Words.Count switch
        {
            <= 2 => Words.Count,
            3 => 2,
            _ => (int)Math.Ceiling(Words.Count * 0.6)
        };
    }

    /// <param name="Score">0..1: share of the phrase found, order and closeness included.</param>
    /// <param name="Start">Start of the matched phrase in the original text.</param>
    /// <param name="Length">Length of the matched phrase in the original text.</param>
    /// <param name="Found">Query words found.</param>
    /// <param name="InOrder">Every word found is in the order typed.</param>
    public sealed record Match(double Score, int Start, int Length, int Found, bool InOrder, bool Exact)
    {
        /// <summary>Letters that differ between the words typed and the words found; 0 = spelled as typed.</summary>
        public int SpellingErrors { get; init; }

        /// <summary>Other words standing between the words found; 0 = they follow each other.</summary>
        public int Gaps { get; init; }
    }

    public static Query ParseQuery(string? text)
    {
        var words = Tokenize(text ?? string.Empty);
        return new Query(words, text ?? string.Empty)
        {
            ExactOnly = SermonTextSearchPattern.TryExtractExactPhrase(text, out _)
        };
    }

    /// <summary>Lower case, accents removed, apostrophes and punctuation as separators (like the SQLite unicode61 index).</summary>
    public static string Fold(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }

    /// <summary>Words of a text with their place in it; runs of number words become one number.</summary>
    public static IReadOnlyList<Token> Tokenize(string text) => NumberWords.Collapse(RawTokens(text));

    /// <summary>The words exactly as typed, folded; numbers in words stay words (as in the index).</summary>
    public static IReadOnlyList<string> RawWords(string? text) => RawTokens(text ?? string.Empty).Select(token => token.Folded).ToList();

    private static List<Token> RawTokens(string text)
    {
        var raw = new List<Token>();
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var isWord = index < text.Length && char.IsLetterOrDigit(text[index]);
            if (isWord && start < 0)
            {
                start = index;
            }
            else if (!isWord && start >= 0)
            {
                var folded = Fold(text[start..index]);
                if (folded.Length > 0)
                {
                    raw.Add(new Token(folded, start, index - start));
                }

                start = -1;
            }
        }

        return raw;
    }

    /// <summary>Same word, allowing one typing error in a word of 4+ letters and two in a word of 8+.</summary>
    public static bool WordsMatch(string typed, string text) => WordDistance(typed, text) >= 0;

    /// <summary>0 = same word; 1 or 2 = typing errors; -1 = different words.</summary>
    public static int WordDistance(string typed, string text)
    {
        if (string.Equals(typed, text, StringComparison.Ordinal))
        {
            return 0;
        }

        var allowed = typed.Length >= 8 ? 2 : typed.Length >= 4 ? 1 : 0;
        if (allowed == 0 || Math.Abs(typed.Length - text.Length) > allowed || char.IsDigit(typed[0]) || char.IsDigit(text[0]))
        {
            return -1;
        }

        var distance = DamerauLevenshtein(typed, text, allowed);
        return distance <= allowed ? distance : -1;
    }

    /// <summary>The distance allowed in this query: see <see cref="Query.IsShortWord"/>; -1 = different words.</summary>
    public static int WordDistance(Query query, string typed, string text)
    {
        if (query.ExactOnly || query.IsShortWord)
        {
            return string.Equals(typed, text, StringComparison.Ordinal) ? 0
                : !query.ExactOnly && typed.Length >= 4 && text.Length <= typed.Length + 2 && text.StartsWith(typed, StringComparison.Ordinal) ? 1
                : -1;
        }

        return WordDistance(typed, text);
    }

    /// <summary>The best place of the phrase in the text, or null when too few of its words are there.</summary>
    public static Match? Find(Query query, string text) => Find(query, Tokenize(text));

    public static Match? Find(Query query, IReadOnlyList<Token> tokens)
    {
        var words = query.Words;
        if (words.Count == 0 || tokens.Count == 0)
        {
            return null;
        }

        // For each word of the text, the query words it can be (and how close).
        var candidates = new List<(int Query, int Distance)>?[tokens.Count];
        var any = false;
        for (var t = 0; t < tokens.Count; t++)
        {
            for (var q = 0; q < words.Count; q++)
            {
                var distance = TokenDistance(query, words[q], tokens[t]);
                if (distance >= 0)
                {
                    (candidates[t] ??= []).Add((q, distance));
                    any = true;
                }
            }
        }

        if (!any)
        {
            return null;
        }

        var window = words.Count * 2 + 4;
        Match? best = null;
        for (var startToken = 0; startToken < tokens.Count; startToken++)
        {
            if (candidates[startToken] is not { } first)
            {
                continue;
            }

            foreach (var (firstQuery, firstDistance) in first)
            {
                // In order: from this word, take each next query word as soon as it comes.
                var used = new bool[words.Count];
                used[firstQuery] = true;
                var found = 1;
                var errors = firstDistance;
                var lastQuery = firstQuery;
                var lastToken = startToken;
                var gaps = 0;
                var inOrder = true;
                for (var t = startToken + 1; t < tokens.Count && t <= startToken + window; t++)
                {
                    if (candidates[t] is not { } next)
                    {
                        continue;
                    }

                    var pick = -1;
                    var pickDistance = 0;
                    foreach (var (q, distance) in next)
                    {
                        if (!used[q] && q > lastQuery && (pick < 0 || q < pick))
                        {
                            pick = q;
                            pickDistance = distance;
                        }
                    }

                    if (pick < 0)
                    {
                        // A word of the phrase out of order still counts, for less.
                        foreach (var (q, distance) in next)
                        {
                            if (!used[q])
                            {
                                pick = q;
                                pickDistance = distance;
                                inOrder = false;
                                break;
                            }
                        }
                    }

                    if (pick < 0)
                    {
                        continue;
                    }

                    used[pick] = true;
                    found++;
                    errors += pickDistance;
                    gaps += t - lastToken - 1;
                    lastToken = t;
                    if (pick > lastQuery)
                    {
                        lastQuery = pick;
                    }

                    if (found == words.Count)
                    {
                        break;
                    }
                }

                if (found < query.Required || (query.ExactOnly && (found < words.Count || !inOrder || gaps > 0)))
                {
                    continue;
                }

                var share = (double)found / words.Count;
                var exact = found == words.Count && inOrder && gaps == 0 && errors == 0;
                var score = share * 0.7
                    + (inOrder ? 0.15 : 0)
                    + 0.1 / (1 + gaps)
                    + (errors == 0 ? 0.05 : 0.05 / (1 + errors));
                if (best is null || score > best.Score + 1e-9)
                {
                    var from = tokens[startToken];
                    var to = tokens[lastToken];
                    best = new Match(Math.Min(1, score), from.Start, to.Start + to.Length - from.Start, found, inOrder, exact) { SpellingErrors = errors, Gaps = gaps };
                }
            }
        }

        return best;
    }

    private static int TokenDistance(Query query, Token typed, Token text)
    {
        if (typed.Number is not null || text.Number is not null)
        {
            return typed.Number is not null && text.Number == typed.Number ? 0 : -1;
        }

        return WordDistance(query, typed.Folded, text.Folded);
    }

    private static int DamerauLevenshtein(string a, string b, int limit)
    {
        var previous2 = new int[b.Length + 1];
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var rowMinimum = current[0];
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var value = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    value = Math.Min(value, previous2[j - 2] + 1);
                }

                current[j] = value;
                rowMinimum = Math.Min(rowMinimum, value);
            }

            if (rowMinimum > limit)
            {
                return limit + 1;
            }

            (previous2, previous, current) = (previous, current, previous2);
        }

        return previous[b.Length];
    }
}

using System.Globalization;
using System.Text;

namespace MessageFlow.Search;

/// <summary>
/// One word of a text: where it is in the original string and its search form.
/// </summary>
public readonly record struct BibleTextToken(int Start, int Length, string Folded, string Stem);

/// <summary>
/// Word handling shared by the Bible search index, the query parser and the result highlighter,
/// so a word found by the search is always the word highlighted on screen. It never changes the
/// stored text: it only builds search keys from it.
///
/// Search key = lower case, accents removed (ténèbres -> tenebres), apostrophes split words
/// (l'archange -> l + archange), then a light plural stem (trompettes -> trompette).
/// </summary>
public static class BibleTextNormalizer
{
    /// <summary>Splits text into words with their position, folded form and stem.</summary>
    public static IReadOnlyList<BibleTextToken> Tokenize(string? text)
    {
        var tokens = new List<BibleTextToken>();
        if (string.IsNullOrEmpty(text))
        {
            return tokens;
        }

        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var isWord = index < text.Length && IsWordCharacter(text[index]);
            if (isWord && start < 0)
            {
                start = index;
            }
            else if (!isWord && start >= 0)
            {
                var folded = Fold(text.AsSpan(start, index - start));
                if (folded.Length > 0)
                {
                    tokens.Add(new BibleTextToken(start, index - start, folded, Stem(folded)));
                }

                start = -1;
            }
        }

        return tokens;
    }

    /// <summary>The stems of every word of <paramref name="text"/>, joined by single spaces.</summary>
    public static string ToStemText(string? text)
    {
        var tokens = Tokenize(text);
        var builder = new StringBuilder(text?.Length ?? 0);
        foreach (var token in tokens)
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(token.Stem);
        }

        return builder.ToString();
    }

    /// <summary>Lower case without accents; œ/æ become oe/ae. Letters and digits only.</summary>
    public static string Fold(ReadOnlySpan<char> word)
    {
        var builder = new StringBuilder(word.Length + 2);
        foreach (var character in word)
        {
            switch (character)
            {
                case 'œ' or 'Œ':
                    builder.Append("oe");
                    continue;
                case 'æ' or 'Æ':
                    builder.Append("ae");
                    continue;
                case 'ß':
                    builder.Append("ss");
                    continue;
            }

            var decomposed = character.ToString().Normalize(NormalizationForm.FormD);
            foreach (var part in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(part) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (char.IsLetterOrDigit(part))
                {
                    builder.Append(char.ToLowerInvariant(part));
                }
            }
        }

        return builder.ToString();
    }

    public static string Fold(string word) => Fold(word.AsSpan());

    /// <summary>
    /// Light plural stem, the same for the index and the query, so singular and plural meet:
    /// trompettes/trompette, eaux/eau, churches/church, lights/light. Short words are kept.
    /// </summary>
    public static string Stem(string folded)
    {
        if (folded.Length <= 3 || !char.IsLetter(folded[^1]))
        {
            return folded;
        }

        if (folded.Length > 4 && folded.EndsWith("es", StringComparison.Ordinal))
        {
            var root = folded[..^2];
            if (root.EndsWith("ch", StringComparison.Ordinal) ||
                root.EndsWith("sh", StringComparison.Ordinal) ||
                root.EndsWith("ss", StringComparison.Ordinal) ||
                root.EndsWith('x'))
            {
                return root;
            }
        }

        if (folded[^1] is 's' or 'x' && folded[^2] != 's')
        {
            return folded[..^1];
        }

        return folded;
    }

    /// <summary>Letters and digits make words; apostrophes, hyphens and punctuation separate them.</summary>
    public static bool IsWordCharacter(char character)
    {
        if (char.IsLetterOrDigit(character))
        {
            return true;
        }

        var category = CharUnicodeInfo.GetUnicodeCategory(character);
        return category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
    }

    /// <summary>
    /// Optimal string alignment distance (Damerau-Levenshtein with adjacent swaps), stopped early
    /// once it is certain to exceed <paramref name="maxDistance"/>.
    /// </summary>
    public static int EditDistance(string a, string b, int maxDistance = int.MaxValue)
    {
        if (Math.Abs(a.Length - b.Length) > maxDistance)
        {
            return maxDistance + 1;
        }

        if (a.Length == 0)
        {
            return b.Length;
        }

        if (b.Length == 0)
        {
            return a.Length;
        }

        var previousPrevious = new int[b.Length + 1];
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
                    value = Math.Min(value, previousPrevious[j - 2] + 1);
                }

                current[j] = value;
                rowMinimum = Math.Min(rowMinimum, value);
            }

            if (rowMinimum > maxDistance)
            {
                return maxDistance + 1;
            }

            (previousPrevious, previous, current) = (previous, current, previousPrevious);
        }

        return previous[b.Length];
    }

    /// <summary>
    /// Smallest edit distance between <paramref name="typed"/> and any beginning of
    /// <paramref name="target"/> at least as long as the typed text minus the allowance, so
    /// "tesalonicien" is close to "thessaloniciens" and "corintien" to "corinthiens".
    /// </summary>
    public static int PrefixEditDistance(string typed, string target, int maxDistance)
    {
        var best = maxDistance + 1;
        var minimumLength = Math.Max(1, typed.Length - maxDistance);
        var maximumLength = Math.Min(target.Length, typed.Length + maxDistance);
        for (var length = minimumLength; length <= maximumLength; length++)
        {
            var distance = EditDistance(typed, target[..length], maxDistance);
            if (distance < best)
            {
                best = distance;
                if (best == 0)
                {
                    break;
                }
            }
        }

        return best;
    }

    /// <summary>How many typing mistakes a word of this length may contain and still match.</summary>
    public static int AllowedTypos(int length) => length switch
    {
        <= 3 => 0,
        <= 5 => 1,
        _ => 2
    };
}

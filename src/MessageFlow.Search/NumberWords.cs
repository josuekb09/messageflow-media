namespace MessageFlow.Search;

/// <summary>
/// Numbers written in words in English, French and Swahili, read as their value so that a phrase
/// typed with digits finds the text written in words and the other way round:
/// "nineteen sixty-three", "nineteen hundred and sixty-three", "mil neuf cent soixante-trois",
/// "elfu moja mia tisa sitini na tatu" and "1963" are the same number. Text is never changed:
/// only the search tokens carry the value.
/// </summary>
internal static class NumberWords
{
    private enum Kind { Value, Hundred, Thousand, SwahiliHundred, SwahiliThousand, Joiner }

    private static readonly Dictionary<string, (Kind Kind, long Value)> Words = Build();

    private static Dictionary<string, (Kind, long)> Build()
    {
        var words = new Dictionary<string, (Kind, long)>(StringComparer.Ordinal);
        void Values(long start, params string[] names)
        {
            for (var index = 0; index < names.Length; index++)
            {
                if (names[index].Length > 0)
                {
                    words[names[index]] = (Kind.Value, start + index);
                }
            }
        }

        void Tens(params string[] names)
        {
            for (var index = 0; index < names.Length; index++)
            {
                words[names[index]] = (Kind.Value, (index + 2) * 10);
            }
        }

        // English
        Values(0, "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
            "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen");
        Tens("twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety");
        words["hundred"] = (Kind.Hundred, 100);
        words["thousand"] = (Kind.Thousand, 1000);
        // French
        Values(0, "zero", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix",
            "onze", "douze", "treize", "quatorze", "quinze", "seize");
        words["une"] = (Kind.Value, 1);
        words["vingt"] = (Kind.Value, 20);
        words["vingts"] = (Kind.Value, 20);
        words["trente"] = (Kind.Value, 30);
        words["quarante"] = (Kind.Value, 40);
        words["cinquante"] = (Kind.Value, 50);
        words["soixante"] = (Kind.Value, 60);
        words["cent"] = (Kind.Hundred, 100);
        words["cents"] = (Kind.Hundred, 100);
        words["mille"] = (Kind.Thousand, 1000);
        words["mil"] = (Kind.Thousand, 1000);
        // Swahili: the count comes after "mia" and "elfu" (mia tisa = 900, elfu moja = 1000).
        Values(0, "sifuri", "moja", "mbili", "tatu", "nne", "tano", "sita", "saba", "nane", "tisa", "kumi");
        words["ishirini"] = (Kind.Value, 20);
        words["thelathini"] = (Kind.Value, 30);
        words["arobaini"] = (Kind.Value, 40);
        words["hamsini"] = (Kind.Value, 50);
        words["sitini"] = (Kind.Value, 60);
        words["sabini"] = (Kind.Value, 70);
        words["themanini"] = (Kind.Value, 80);
        words["tisini"] = (Kind.Value, 90);
        words["mia"] = (Kind.SwahiliHundred, 100);
        words["elfu"] = (Kind.SwahiliThousand, 1000);
        // "and" inside a number: one hundred and five, vingt et un, sitini na tatu.
        words["and"] = (Kind.Joiner, 0);
        words["et"] = (Kind.Joiner, 0);
        words["na"] = (Kind.Joiner, 0);
        return words;
    }

    /// <summary>Digits become numbers; each run of number words becomes one number token covering them.</summary>
    public static IReadOnlyList<PhraseMatcher.Token> Collapse(IReadOnlyList<PhraseMatcher.Token> tokens)
    {
        var result = new List<PhraseMatcher.Token>(tokens.Count);
        var index = 0;
        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token.Folded.All(char.IsDigit))
            {
                result.Add(token with { Number = token.Folded.Length <= 15 ? long.Parse(token.Folded) : null });
                index++;
                continue;
            }

            if (!IsNumberWord(token.Folded))
            {
                result.Add(token);
                index++;
                continue;
            }

            var end = index;
            while (end + 1 < tokens.Count &&
                   (IsNumberWord(tokens[end + 1].Folded) ||
                    (IsJoiner(tokens[end + 1].Folded) && end + 2 < tokens.Count && IsNumberWord(tokens[end + 2].Folded))))
            {
                end++;
            }

            foreach (var (from, to, value) in Read(tokens, index, end))
            {
                var first = tokens[from];
                var last = tokens[to];
                result.Add(new PhraseMatcher.Token(first.Folded, first.Start, last.Start + last.Length - first.Start, value));
            }

            index = end + 1;
        }

        return result;
    }

    private static bool IsNumberWord(string folded) => Words.TryGetValue(folded, out var word) && word.Kind != Kind.Joiner;

    private static bool IsJoiner(string folded) => Words.TryGetValue(folded, out var word) && word.Kind == Kind.Joiner;

    /// <summary>The numbers of a run of number words (several when the words do not make one number).</summary>
    private static IEnumerable<(int From, int To, long Value)> Read(IReadOnlyList<PhraseMatcher.Token> tokens, int from, int to)
    {
        var groups = new List<(int From, int To, long Value)>();
        long total = 0, current = 0;
        var groupStart = from;
        var lastWord = from;
        var hasValue = false;

        void Close(int end)
        {
            if (hasValue)
            {
                groups.Add((groupStart, end, total + current));
            }

            total = 0;
            current = 0;
            hasValue = false;
        }

        for (var index = from; index <= to; index++)
        {
            var (kind, value) = Words[tokens[index].Folded];
            switch (kind)
            {
                case Kind.Joiner:
                    continue;
                case Kind.Hundred:
                    current = (current == 0 ? 1 : current) * 100;
                    break;
                case Kind.Thousand:
                    total += (current == 0 ? 1 : current) * 1000;
                    current = 0;
                    break;
                case Kind.SwahiliHundred or Kind.SwahiliThousand:
                {
                    // mia / elfu + count (moja when the count is left out).
                    var count = 1L;
                    if (index + 1 <= to && Words[tokens[index + 1].Folded] is { Kind: Kind.Value, Value: > 0 and < 100 } next)
                    {
                        count = next.Value;
                        index++;
                    }

                    if (kind == Kind.SwahiliThousand)
                    {
                        total += count * 1000;
                    }
                    else
                    {
                        current += count * 100;
                    }

                    break;
                }

                default:
                {
                    var low = current % 100;
                    if (!hasValue || low == 0)
                    {
                        current += value;
                    }
                    else if (low % 10 == 0 && low >= 20 && (value < 10 || (value < 20 && low is 60 or 80)))
                    {
                        current += value; // sixty three, soixante-treize, quatre-vingt-dix
                    }
                    else if (low < 10 && value == 20 && current < 10)
                    {
                        current *= 20; // quatre-vingt
                    }
                    else
                    {
                        Close(lastWord);
                        groupStart = index;
                        current = value;
                    }

                    break;
                }
            }

            hasValue = true;
            lastWord = index;
        }

        Close(lastWord);

        // "nineteen sixty-three", "nineteen fifty six": a year said in two halves.
        var merged = new List<(int From, int To, long Value)>();
        for (var index = 0; index < groups.Count; index++)
        {
            if (index + 1 < groups.Count && groups[index].Value is >= 10 and <= 99 && groups[index + 1].Value is >= 0 and <= 99)
            {
                merged.Add((groups[index].From, groups[index + 1].To, groups[index].Value * 100 + groups[index + 1].Value));
                index++;
            }
            else
            {
                merged.Add(groups[index]);
            }
        }

        return merged;
    }
}

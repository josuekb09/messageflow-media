using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using MessageFlow.Search;

namespace MessageFlow.App.Controls;

public sealed class HighlightedTextBlock : TextBlock
{
    public static readonly DependencyProperty SourceTextProperty =
        DependencyProperty.Register(
            nameof(SourceText),
            typeof(string),
            typeof(HighlightedTextBlock),
            new PropertyMetadata(string.Empty, OnHighlightPropertyChanged));

    public static readonly DependencyProperty HighlightQueryProperty =
        DependencyProperty.Register(
            nameof(HighlightQuery),
            typeof(string),
            typeof(HighlightedTextBlock),
            new PropertyMetadata(string.Empty, OnHighlightPropertyChanged));

    /// <summary>
    /// Bible search stems separated by spaces. When set, the words of <see cref="SourceText"/>
    /// whose search stem is in this list are highlighted (accents, case and plurals ignored), and
    /// <see cref="HighlightQuery"/> is not used.
    /// </summary>
    public static readonly DependencyProperty MatchStemsProperty =
        DependencyProperty.Register(
            nameof(MatchStems),
            typeof(string),
            typeof(HighlightedTextBlock),
            new PropertyMetadata(string.Empty, OnHighlightPropertyChanged));

    /// <summary>The exact words to highlight, "start+length" separated by spaces. Wins over the two others.</summary>
    public static readonly DependencyProperty MatchRangesProperty =
        DependencyProperty.Register(
            nameof(MatchRanges),
            typeof(string),
            typeof(HighlightedTextBlock),
            new PropertyMetadata(string.Empty, OnHighlightPropertyChanged));

    public string MatchRanges
    {
        get => (string)GetValue(MatchRangesProperty);
        set => SetValue(MatchRangesProperty, value);
    }

    public string MatchStems
    {
        get => (string)GetValue(MatchStemsProperty);
        set => SetValue(MatchStemsProperty, value);
    }

    public string SourceText
    {
        get => (string)GetValue(SourceTextProperty);
        set => SetValue(SourceTextProperty, value);
    }

    public string HighlightQuery
    {
        get => (string)GetValue(HighlightQueryProperty);
        set => SetValue(HighlightQueryProperty, value);
    }

    private static void OnHighlightPropertyChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs args)
    {
        ((HighlightedTextBlock)dependencyObject).RefreshInlines();
    }

    private void RefreshInlines()
    {
        Inlines.Clear();

        var source = SourceText ?? string.Empty;
        if (source.Length == 0)
        {
            return;
        }

        var ranges = !string.IsNullOrWhiteSpace(MatchRanges)
            ? ReadRanges(source, MatchRanges)
            : string.IsNullOrWhiteSpace(MatchStems)
            ? FindHighlightRanges(source, HighlightQuery).ToList()
            : FindStemRanges(source, MatchStems).ToList();
        if (ranges.Count == 0)
        {
            Inlines.Add(new Run(source));
            return;
        }

        var position = 0;
        foreach (var range in ranges)
        {
            if (range.Start > position)
            {
                Inlines.Add(new Run(source[position..range.Start]));
            }

            var highlighted = new Run(source.Substring(range.Start, range.Length))
            {
                Background = (Application.Current?.TryFindResource("HighlightBackgroundBrush") as Brush)
                    ?? new SolidColorBrush(Color.FromRgb(14, 116, 144)),
                Foreground = (Application.Current?.TryFindResource("HighlightForegroundBrush") as Brush)
                    ?? Brushes.White,
                FontWeight = FontWeights.SemiBold,
                TextDecorations = System.Windows.TextDecorations.Underline
            };
            highlighted.SetValue(Typography.CapitalsProperty, FontCapitals.Normal);
            Inlines.Add(highlighted);
            position = range.Start + range.Length;
        }

        if (position < source.Length)
        {
            Inlines.Add(new Run(source[position..]));
        }
    }

    private static List<TextRange> ReadRanges(string source, string ranges) =>
        ranges.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(range => range.Split('+'))
            .Select(parts => new TextRange(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture)))
            .Where(range => range.Start + range.Length <= source.Length)
            .ToList();

    internal static IReadOnlyList<(int Start, int Length)> FindStemMatches(string source, string stems)
    {
        return FindStemRanges(source, stems).Select(range => (range.Start, range.Length)).ToList();
    }

    private static IReadOnlyList<TextRange> FindStemRanges(string source, string stems)
    {
        var wanted = stems.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        if (wanted.Count == 0)
        {
            return [];
        }

        return BibleTextNormalizer.Tokenize(source)
            .Where(token => wanted.Contains(token.Stem) || wanted.Contains(token.Folded))
            .Select(token => new TextRange(token.Start, token.Length))
            .ToList();
    }

    private static IReadOnlyList<TextRange> FindHighlightRanges(string source, string? query)
    {
        var pattern = SermonTextSearchPattern.Create(query);
        if (pattern.IsEmpty)
        {
            return [];
        }

        var normalized = BuildNormalizedMap(source);
        if (normalized.Text.Length == 0)
        {
            return [];
        }

        if (pattern.IsExactPhrase)
        {
            return FindPhraseRanges(normalized, pattern.NormalizedQuery);
        }

        // 1.0.13: only the phrase itself, where it is (typing errors and missing words allowed),
        // never every occurrence of every word.
        return FindPhraseMatchRanges(source, query!);
    }

    internal static IReadOnlyList<(int Start, int Length)> FindPhraseMatches(string source, string query) =>
        FindPhraseMatchRanges(source, query).Select(range => (range.Start, range.Length)).ToList();

    private static IReadOnlyList<TextRange> FindPhraseMatchRanges(string source, string query)
    {
        var parsed = PhraseMatcher.ParseQuery(query);
        var tokens = PhraseMatcher.Tokenize(source);
        var ranges = new List<TextRange>();
        var bestScore = 0.0;
        var from = 0;
        while (from < tokens.Count)
        {
            var rest = tokens.Skip(from).ToList();
            var match = PhraseMatcher.Find(parsed, rest);
            if (match is null)
            {
                break;
            }

            // The phrase again further on, not a weaker scatter of its words.
            if (ranges.Count > 0 && match.Score < bestScore - 0.1)
            {
                break;
            }

            bestScore = Math.Max(bestScore, match.Score);
            ranges.Add(new TextRange(match.Start, match.Length));
            var end = match.Start + match.Length;
            var consumed = rest.FindIndex(token => token.Start >= end);
            from += consumed < 0 ? rest.Count : Math.Max(1, consumed);
        }

        return ranges;
    }

    private static IReadOnlyList<TextRange> FindPhraseRanges(NormalizedTextMap normalized, string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
        {
            return [];
        }

        var ranges = new List<TextRange>();
        var searchIndex = 0;
        while (searchIndex < normalized.Text.Length)
        {
            var matchIndex = normalized.Text.IndexOf(phrase, searchIndex, StringComparison.OrdinalIgnoreCase);
            if (matchIndex < 0)
            {
                break;
            }

            AddMappedRange(ranges, normalized, matchIndex, phrase.Length);
            searchIndex = matchIndex + phrase.Length;
        }

        return MergeRanges(ranges);
    }

    private static void AddMappedRange(
        ICollection<TextRange> ranges,
        NormalizedTextMap normalized,
        int normalizedStart,
        int normalizedLength)
    {
        var normalizedEnd = normalizedStart + normalizedLength - 1;
        if (normalizedStart < 0 ||
            normalizedEnd < normalizedStart ||
            normalizedStart >= normalized.SourceIndexes.Count ||
            normalizedEnd >= normalized.SourceIndexes.Count)
        {
            return;
        }

        var sourceStart = normalized.SourceIndexes[normalizedStart];
        var sourceEnd = normalized.SourceIndexes[normalizedEnd] + 1;
        while (sourceStart < sourceEnd && char.IsWhiteSpace(normalized.Source[sourceStart]))
        {
            sourceStart++;
        }

        while (sourceEnd > sourceStart && char.IsWhiteSpace(normalized.Source[sourceEnd - 1]))
        {
            sourceEnd--;
        }

        if (sourceEnd > sourceStart)
        {
            ranges.Add(new TextRange(sourceStart, sourceEnd - sourceStart));
        }
    }

    private static IReadOnlyList<TextRange> MergeRanges(IEnumerable<TextRange> ranges)
    {
        var ordered = ranges
            .Where(range => range.Length > 0)
            .OrderBy(range => range.Start)
            .ToList();
        if (ordered.Count <= 1)
        {
            return ordered;
        }

        var merged = new List<TextRange> { ordered[0] };
        foreach (var range in ordered.Skip(1))
        {
            var previous = merged[^1];
            var previousEnd = previous.Start + previous.Length;
            if (range.Start <= previousEnd)
            {
                merged[^1] = previous with
                {
                    Length = Math.Max(previousEnd, range.Start + range.Length) - previous.Start
                };
                continue;
            }

            merged.Add(range);
        }

        return merged;
    }

    private static NormalizedTextMap BuildNormalizedMap(string source)
    {
        var text = new StringBuilder(source.Length);
        var sourceIndexes = new List<int>(source.Length);
        var pendingSpaceIndex = (int?)null;
        for (var index = 0; index < source.Length; index++)
        {
            var character = source[index];
            if (character is '\u200B' or '\u200C' or '\u200D' or '\uFEFF' or '\uFFFD')
            {
                continue;
            }

            var mapped = character switch
            {
                '\'' or '\u2018' or '\u2019' or '\u201A' or '\u201B' or '`' or '\u00B4' => '\'',
                '"' or '\u201C' or '\u201D' or '\u201E' or '\u201F' => ' ',
                '\r' or '\n' or '\t' => ' ',
                _ when char.IsWhiteSpace(character) => ' ',
                _ when char.IsControl(character) => ' ',
                _ when char.IsPunctuation(character) || char.IsSymbol(character) => ' ',
                _ => char.ToUpperInvariant(character)
            };

            if (mapped == ' ')
            {
                pendingSpaceIndex ??= index;
                continue;
            }

            if (pendingSpaceIndex is not null && text.Length > 0)
            {
                text.Append(' ');
                sourceIndexes.Add(pendingSpaceIndex.Value);
            }

            pendingSpaceIndex = null;
            text.Append(mapped);
            sourceIndexes.Add(index);
        }

        return new NormalizedTextMap(source, text.ToString(), sourceIndexes);
    }

    private sealed record NormalizedTextMap(
        string Source,
        string Text,
        IReadOnlyList<int> SourceIndexes);

    private readonly record struct TextRange(int Start, int Length);
}

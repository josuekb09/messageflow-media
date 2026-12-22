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

    /// <summary>1.0.14: in a scrolling preview, brings the first highlighted words into view.</summary>
    public bool ScrollToMatch { get; set; }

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
        firstMatch = null;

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
        if (ScrollToMatch)
        {
            QueueScroll();
        }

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
                Background = (Application.Current?.TryFindResource("MatchBackgroundBrush") as Brush)
                    ?? new SolidColorBrush(Color.FromRgb(56, 189, 248)),
                Foreground = (Application.Current?.TryFindResource("MatchForegroundBrush") as Brush)
                    ?? Brushes.Black,
                FontWeight = FontWeights.Bold,
                TextDecorations = System.Windows.TextDecorations.Underline
            };
            highlighted.SetValue(Typography.CapitalsProperty, FontCapitals.Normal);
            firstMatch ??= highlighted;
            Inlines.Add(highlighted);
            position = range.Start + range.Length;
        }

        if (position < source.Length)
        {
            Inlines.Add(new Run(source[position..]));
        }
    }

    private Run? firstMatch;
    private bool scrollQueued;

    /// <summary>After the layout: the first match on the second line of the view; without a match, the top.</summary>
    private void QueueScroll()
    {
        if (scrollQueued)
        {
            return;
        }

        scrollQueued = true;
        Dispatcher.BeginInvoke(
            () =>
            {
                scrollQueued = false;
                DependencyObject? parent = this;
                while (parent is not null and not ScrollViewer)
                {
                    parent = VisualTreeHelper.GetParent(parent);
                }

                if (parent is not ScrollViewer { Content: Visual content } viewer)
                {
                    return;
                }

                var top = 0.0;
                if (firstMatch?.ContentStart.GetCharacterRect(LogicalDirection.Forward) is { IsEmpty: false } place)
                {
                    top = TransformToAncestor(content).Transform(place.TopLeft).Y - (viewer.ViewportHeight >= 3 * place.Height ? place.Height : 0);
                }

                viewer.ScrollToVerticalOffset(Math.Max(0, top));
            },
            System.Windows.Threading.DispatcherPriority.Loaded);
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
        if (PhraseMatcher.Find(parsed, tokens) is not { } best)
        {
            return [];
        }

        // Every place as good as the best one, before it as well as after it. Beside the exact
        // phrase, only the phrase itself counts, not its words scattered elsewhere.
        var ranges = new List<TextRange>();
        void Collect(IReadOnlyList<PhraseMatcher.Token> part)
        {
            if (PhraseMatcher.Find(parsed, part) is not { } match ||
                match.Score < best.Score - 0.1 ||
                best.Exact && match.Gaps > 0)
            {
                return;
            }

            ranges.Add(new TextRange(match.Start, match.Length));
            Collect(part.Where(token => token.Start + token.Length <= match.Start).ToList());
            Collect(part.Where(token => token.Start >= match.Start + match.Length).ToList());
        }

        Collect(tokens);
        return ranges.OrderBy(range => range.Start).ToList();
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

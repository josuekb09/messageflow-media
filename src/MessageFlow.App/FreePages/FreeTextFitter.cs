using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App.Services;

namespace MessageFlow.App.FreePages;

/// <summary>Where and how large the text of a free page is drawn on a stage of a given size.</summary>
public sealed record FreeTextLayout(
    IReadOnlyList<string> Pages,
    double FontSize,
    double LineHeight,
    Thickness Margin,
    double AvailableWidth,
    double AvailableHeight)
{
    /// <summary>Size of the reference line above the text; 0 when the page has none.</summary>
    public double ReferenceFontSize { get; init; }

    /// <summary>Space between the reference and the text.</summary>
    public double ReferenceGap { get; init; }

    /// <summary>Height of the reference (all its lines) at <see cref="ReferenceFontSize"/>.</summary>
    public double ReferenceHeight { get; init; }

    /// <summary>Widest a reference line may be, centred (see <see cref="ProjectionTitle"/>).</summary>
    public double ReferenceWidth { get; init; }
}

/// <summary>
/// Fits free-page text on the projection stage with the one projection rule (ProjectionSizeRule):
/// the largest size at which the whole text and every whole word fit inside the margins, between
/// 1/14 and 1/6 of the screen height per line; text too long at the smallest size is cut into
/// pages at line breaks (then sentences, then words), so nothing is ever cut off. The text itself is never changed: line breaks, blank lines and
/// spaces are kept as pasted (only Windows line endings are read as line breaks).
/// </summary>
public static class FreeTextFitter
{
    private const double Step = 0.5;

    public static double LineHeightFactor => ProjectionSizeRule.LineHeightFactor;

    public static Thickness DefaultMargin(double stageWidth, double stageHeight) =>
        new(
            stageWidth * ProjectionSizeRule.MarginFraction,
            stageHeight * ProjectionSizeRule.MarginFraction,
            stageWidth * ProjectionSizeRule.MarginFraction,
            stageHeight * ProjectionSizeRule.MarginFraction);

    public static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    public static FreeTextLayout Fit(
        string text,
        double stageWidth,
        double stageHeight,
        FontFamily fontFamily,
        FontWeight fontWeight,
        TextAlignment alignment,
        double sizeFactor = 1.0,
        Thickness? margin = null,
        string? reference = null)
    {
        var appliedMargin = margin ?? DefaultMargin(stageWidth, stageHeight);
        // The stage draws the words 4 units inside the margins on every side.
        var width = Math.Max(50, stageWidth - appliedMargin.Left - appliedMargin.Right - 8);
        var fullHeight = Math.Max(50, stageHeight - appliedMargin.Top - appliedMargin.Bottom - 8);
        var body = NormalizeLineEndings(text ?? string.Empty);
        var factor = Math.Clamp(sizeFactor, 0.3, 1.0);

        // The reference is the page's title: at the top, centred, at the size every projected title
        // has (ProjectionTitle); the words get the height that is left.
        var title = ProjectionTitle.Fit(NormalizeLineEndings(reference ?? string.Empty), width, stageHeight, fontFamily, FontWeights.Bold);
        var referenceGap = title.Lines == 0 ? 0 : Math.Round(stageHeight * ProjectionTitle.GapFraction);
        var height = Math.Max(50, fullHeight - title.Height - referenceGap);

        FreeTextLayout Result(IReadOnlyList<string> pages, double size) =>
            new(pages, size, size * LineHeightFactor, appliedMargin, width, height)
            {
                ReferenceFontSize = title.Lines == 0 ? 0 : title.FontSize,
                ReferenceGap = referenceGap,
                ReferenceHeight = title.Height,
                ReferenceWidth = title.Width
            };

        if (string.IsNullOrWhiteSpace(body))
        {
            return Result([body], 40);
        }

        var minimum = ProjectionSizeRule.MinimumFontSize(stageHeight);
        var maximum = ProjectionSizeRule.CapFontSize(stageHeight);
        var single = LargestFit([body], width, height, fontFamily, fontWeight, alignment, 6, maximum);
        if (single >= minimum)
        {
            var size = Math.Max(minimum, Math.Floor(single * factor / Step) * Step);
            return Result([body], size);
        }

        // Too long for one screen at the smallest size: as few pages as at that size, each at the
        // largest size that needs no more pages.
        var pages = Paginate(body, width, height, fontFamily, fontWeight, alignment, minimum);
        var pageSize = LargestFit(pages, width, height, fontFamily, fontWeight, alignment, 6, minimum);
        if (pageSize >= minimum)
        {
            var high = maximum;
            while (high - pageSize > 1)
            {
                var middle = Math.Floor((pageSize + high) / 2 / Step) * Step;
                var candidate = Paginate(body, width, height, fontFamily, fontWeight, alignment, middle);
                if (candidate.Count <= pages.Count &&
                    candidate.All(page => Fits(page.TrimEnd('\n'), width, height, fontFamily, fontWeight, alignment, middle)))
                {
                    (pageSize, pages) = (middle, candidate);
                }
                else
                {
                    high = middle;
                }
            }

            var asked = Math.Max(minimum, Math.Floor(pageSize * factor / Step) * Step);
            if (asked < pageSize)
            {
                (pageSize, pages) = (asked, Paginate(body, width, height, fontFamily, fontWeight, alignment, asked));
            }
        }

        return Result(pages, pageSize);
    }

    /// <summary>True when the text and each of its words fit whole inside the area.</summary>
    public static bool Fits(
        string text,
        double width,
        double height,
        FontFamily fontFamily,
        FontWeight fontWeight,
        TextAlignment alignment,
        double fontSize)
    {
        var block = ProjectionTextDrawing.Exact(new TextBlock
        {
            Text = text,
            FontFamily = fontFamily,
            FontWeight = fontWeight,
            FontSize = fontSize,
            LineHeight = fontSize * LineHeightFactor,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextAlignment = alignment,
            TextWrapping = TextWrapping.Wrap
        });
        block.Measure(new Size(width, double.PositiveInfinity));
        return block.DesiredSize.Width <= width &&
               block.DesiredSize.Height <= height &&
               WidestWord(text, fontFamily, fontWeight, fontSize) <= width;
    }

    private static double LargestFit(
        IReadOnlyList<string> pages,
        double width,
        double height,
        FontFamily fontFamily,
        FontWeight fontWeight,
        TextAlignment alignment,
        double low,
        double high)
    {
        bool AllFit(double size) => pages.All(page => Fits(page.TrimEnd('\n'), width, height, fontFamily, fontWeight, alignment, size));
        if (AllFit(high))
        {
            return high;
        }

        if (!AllFit(low))
        {
            return low;
        }

        while (high - low > Step)
        {
            var middle = Math.Floor((low + high) / 2 / Step) * Step;
            if (middle <= low)
            {
                break;
            }

            if (AllFit(middle))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private static List<string> Paginate(
        string text,
        double width,
        double height,
        FontFamily fontFamily,
        FontWeight fontWeight,
        TextAlignment alignment,
        double fontSize)
    {
        // Units keep their own line break so joining the pages gives back the exact text.
        var units = new List<string>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var unit = lines[i] + (i < lines.Length - 1 ? "\n" : string.Empty);
            if (Fits(unit.TrimEnd('\n'), width, height, fontFamily, fontWeight, alignment, fontSize))
            {
                units.Add(unit);
                continue;
            }

            // A single line longer than a screen: cut between sentences, spaces kept; a sentence
            // longer than a screen is cut between words.
            foreach (var sentence in Pieces(unit, afterSentence: true))
            {
                if (Fits(sentence.TrimEnd('\n'), width, height, fontFamily, fontWeight, alignment, fontSize))
                {
                    units.Add(sentence);
                }
                else
                {
                    units.AddRange(Pieces(sentence, afterSentence: false));
                }
            }
        }

        var pages = new List<string>();
        var current = string.Empty;
        foreach (var unit in units)
        {
            var candidate = current + unit;
            if (current.Length > 0 && !Fits(candidate.TrimEnd('\n'), width, height, fontFamily, fontWeight, alignment, fontSize))
            {
                pages.Add(current);
                current = unit;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            pages.Add(current);
        }

        return pages;
    }

    /// <summary>The line cut after the spaces that follow a sentence, or after every space.</summary>
    private static List<string> Pieces(string line, bool afterSentence)
    {
        var pieces = new List<string>();
        var start = 0;
        for (var i = 1; i < line.Length; i++)
        {
            if (line[i] != ' ' && line[i - 1] == ' ' &&
                (!afterSentence || EndsSentence(line, i - 1)))
            {
                pieces.Add(line[start..i]);
                start = i;
            }
        }

        pieces.Add(line[start..]);
        return pieces;
    }

    private static bool EndsSentence(string line, int at)
    {
        while (at >= 0 && line[at] == ' ')
        {
            at--;
        }

        while (at >= 0 && "\"')]}»”’\u00A0\u202F".Contains(line[at]))
        {
            at--;
        }

        return at >= 0 && ".!?…".Contains(line[at]);
    }

    private static double WidestWord(string text, FontFamily fontFamily, FontWeight fontWeight, double fontSize)
    {
        var typeface = new Typeface(fontFamily, FontStyles.Normal, fontWeight, FontStretches.Normal);
        double widest = 0;
        foreach (var word in text.Split([' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Distinct())
        {
            var formatted = new FormattedText(word, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, fontSize, Brushes.White, 1.0);
            widest = Math.Max(widest, formatted.WidthIncludingTrailingWhitespace);
        }

        return widest;
    }
}

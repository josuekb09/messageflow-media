using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
}

/// <summary>
/// Fits free-page text on the projection stage with the same rules as the library auto-fit:
/// the largest size at which the whole text and every whole word fit inside safe margins; text
/// too long for one screen at a readable size is cut into pages at line breaks (then words), so
/// nothing is ever cut off. The text itself is never changed: line breaks, blank lines and
/// spaces are kept as pasted (only Windows line endings are read as line breaks).
/// </summary>
public static class FreeTextFitter
{
    private const double SafetyBuffer = 8;
    private const double Step = 0.5;

    public static double LineHeightFactor => 1.14;

    public static Thickness DefaultMargin(double stageWidth, double stageHeight) =>
        new(
            Math.Clamp(stageWidth * 0.032, 24, 58),
            Math.Clamp(stageHeight * 0.030, 20, 52),
            Math.Clamp(stageWidth * 0.032, 24, 58),
            Math.Clamp(stageHeight * 0.030, 20, 52));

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
        var width = Math.Max(50, stageWidth - appliedMargin.Left - appliedMargin.Right - SafetyBuffer);
        var fullHeight = Math.Max(50, stageHeight - appliedMargin.Top - appliedMargin.Bottom - SafetyBuffer);
        var body = NormalizeLineEndings(text ?? string.Empty);
        var factor = Math.Clamp(sizeFactor, 0.3, 1.0);

        // The reference sits above the words, smaller, with clear space below it (as the Bible
        // projection shows a verse's reference); the words get the height that is left.
        var hasReference = !string.IsNullOrWhiteSpace(reference);
        var referenceSize = hasReference ? ReferenceFontSize(stageHeight) : 0;
        var referenceHeight = hasReference ? MeasureHeight(reference!, width, fontFamily, fontWeight, alignment, referenceSize) : 0;
        var referenceGap = hasReference ? ReferenceGapFor(referenceSize) : 0;
        var height = Math.Max(50, fullHeight - referenceHeight - referenceGap);

        FreeTextLayout Result(IReadOnlyList<string> pages, double size)
        {
            if (hasReference && referenceSize > size * MaxReferenceShare)
            {
                // Never as large as the words: a short reference above long text shrinks with it.
                referenceSize = Math.Max(12, Math.Floor(size * MaxReferenceShare / Step) * Step);
                referenceHeight = MeasureHeight(reference!, width, fontFamily, fontWeight, alignment, referenceSize);
                referenceGap = ReferenceGapFor(referenceSize);
            }

            return new FreeTextLayout(pages, size, size * LineHeightFactor, appliedMargin, width, height)
            {
                ReferenceFontSize = referenceSize,
                ReferenceGap = referenceGap,
                ReferenceHeight = referenceHeight
            };
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return Result([body], 40);
        }

        var minimum = Math.Max(14, stageHeight * 0.022);
        var maximum = Math.Clamp(stageHeight * 0.16, 40, 240);
        var single = LargestFit([body], width, height, fontFamily, fontWeight, alignment, 6, maximum);
        if (single >= minimum)
        {
            var size = Math.Max(Math.Min(single, minimum), Math.Floor(single * factor / Step) * Step);
            return Result([body], size);
        }

        // Too long for one screen at a readable size: pages at line breaks, then at words.
        var pageSize = Math.Max(minimum, stageHeight * 0.045) * factor;
        pageSize = Math.Max(minimum, pageSize);
        var pages = Paginate(body, width, height, fontFamily, fontWeight, alignment, pageSize);
        var fitted = LargestFit(pages, width, height, fontFamily, fontWeight, alignment, 6, pageSize);
        return Result(pages, fitted);
    }

    /// <summary>The reference is at most this share of the words' size.</summary>
    public const double MaxReferenceShare = 0.8;

    /// <summary>Reference size before it is compared with the words: about 7% of the screen height.</summary>
    public static double ReferenceFontSize(double stageHeight) => Math.Clamp(stageHeight * 0.068, 18, 72);

    public static double ReferenceGapFor(double referenceSize) => Math.Round(referenceSize * 0.8);

    private static double MeasureHeight(string text, double width, FontFamily fontFamily, FontWeight fontWeight, TextAlignment alignment, double fontSize)
    {
        var block = new TextBlock
        {
            Text = NormalizeLineEndings(text),
            FontFamily = fontFamily,
            FontWeight = fontWeight,
            FontSize = fontSize,
            LineHeight = fontSize * LineHeightFactor,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextAlignment = alignment,
            TextWrapping = TextWrapping.Wrap
        };
        block.Measure(new Size(width, double.PositiveInfinity));
        return block.DesiredSize.Height;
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
        var block = new TextBlock
        {
            Text = text,
            FontFamily = fontFamily,
            FontWeight = fontWeight,
            FontSize = fontSize,
            LineHeight = fontSize * LineHeightFactor,
            TextAlignment = alignment,
            TextWrapping = TextWrapping.Wrap
        };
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
        bool AllFit(double size) => pages.All(page => Fits(page, width, height, fontFamily, fontWeight, alignment, size));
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

            // A single line longer than a screen: cut between words, spaces kept.
            var start = 0;
            for (var j = 0; j < unit.Length; j++)
            {
                if (unit[j] == ' ' && j > start)
                {
                    units.Add(unit[start..(j + 1)]);
                    start = j + 1;
                }
            }

            if (start < unit.Length)
            {
                units.Add(unit[start..]);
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

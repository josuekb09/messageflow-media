using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MessageFlow.App.Services;

/// <summary>How the title line(s) at the top of the projector are drawn.</summary>
/// <param name="FontSize">Text size.</param>
/// <param name="LineHeight">Height of one line.</param>
/// <param name="Height">Height of all the lines; 0 without a title.</param>
/// <param name="Width">Widest a line may be: the whole stage, or less so a long title breaks into even lines.</param>
/// <param name="Lines">Number of lines.</param>
public readonly record struct ProjectionTitleLayout(double FontSize, double LineHeight, double Height, double Width, int Lines);

/// <summary>
/// 1.0.14: one title rule for every kind of text (Bible, sermons, books, songs, church songs, free
/// pages), read from the back of the church. The size is a share of the screen height:
///   * 8 % when the whole title fits on one line (twice the 4 % used before), else 7 % or 6 %;
///   * a longer title wraps between words, into two even lines, at 6 %, 5 % or 4.5 %;
///   * only a title too long for that (some are 250 characters) keeps the former 4 %.
/// A title is never cut and never changed. The body keeps its own rule and its readable minimum.
/// </summary>
public static class ProjectionTitle
{
    public const double LargestFraction = 0.08;
    public const double SmallestFraction = 0.04;

    /// <summary>Space between the title and the area of the body, as a share of the screen height.</summary>
    public const double GapFraction = 0.01;

    private static readonly double[] OneLineFractions = [LargestFraction, 0.07, 0.06];
    private static readonly double[] TwoLineFractions = [0.06, 0.05, 0.045];

    public static ProjectionTitleLayout Fit(string title, double width, double screenHeight, FontFamily font, FontWeight weight)
    {
        var largest = Math.Max(12, screenHeight * LargestFraction);
        if (string.IsNullOrWhiteSpace(title) || width <= 0)
        {
            return new ProjectionTitleLayout(largest, largest * ProjectionSizeRule.LineHeightFactor, 0, Math.Max(0, width), 0);
        }

        var block = ProjectionTextDrawing.Exact(new TextBlock
        {
            Text = title,
            FontFamily = font,
            FontWeight = weight,
            FontSize = 100,
            TextAlignment = TextAlignment.Center,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight
        });

        // Glyph widths scale with the size: one measure tells where the title fits on one line.
        // The paragraph number counts as three digits, so the size does not move inside a sermon.
        var oneLineAt100 = WidthAt100(block, title) + (SpareDigits(title) * WidthAt100(block, "0"));
        var widestWordAt100 = title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Max(word => WidthAt100(block, word));
        if (!title.Contains('\n', StringComparison.Ordinal))
        {
            foreach (var fraction in OneLineFractions)
            {
                var size = Math.Max(12, screenHeight * fraction);
                if (oneLineAt100 * size / 100 <= width - 1)
                {
                    var line = size * ProjectionSizeRule.LineHeightFactor;
                    return new ProjectionTitleLayout(size, line, line, width, 1);
                }
            }
        }

        block.Text = title;
        block.TextWrapping = TextWrapping.Wrap;
        foreach (var fraction in TwoLineFractions.Append(SmallestFraction))
        {
            var size = Math.Max(12, screenHeight * fraction);
            var line = size * ProjectionSizeRule.LineHeightFactor;
            block.FontSize = size;
            block.LineHeight = line;
            var lines = LinesAt(block, width, line);
            var wordsWhole = widestWordAt100 * size / 100 <= width;
            if (fraction > SmallestFraction && (lines > 2 || !wordsWhole))
            {
                continue;
            }

            return new ProjectionTitleLayout(size, line, lines * line, EvenWidth(block, width, line, lines, widestWordAt100 * size / 100), lines);
        }

        throw new InvalidOperationException("unreachable: the smallest title size is always accepted");
    }

    /// <summary>The narrowest width that needs no more lines: "a long first line / one word" becomes two even lines.</summary>
    private static double EvenWidth(TextBlock block, double width, double line, int lines, double widestWord)
    {
        if (lines < 2)
        {
            return width;
        }

        var low = Math.Min(width, Math.Max(width / lines, widestWord + 1));
        var high = width;
        for (var i = 0; i < 9 && high - low > 2; i++)
        {
            var middle = (low + high) / 2;
            if (LinesAt(block, middle, line) <= lines)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return Math.Min(width, Math.Ceiling(high) + 1);
    }

    private static int LinesAt(TextBlock block, double width, double line)
    {
        block.Measure(new Size(width, double.PositiveInfinity));
        return Math.Max(1, (int)Math.Round(block.DesiredSize.Height / line));
    }

    private static double WidthAt100(TextBlock block, string text)
    {
        block.Text = text;
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return block.DesiredSize.Width;
    }

    /// <summary>"… · Paragraph 7": two digits short of a three-digit number.</summary>
    private static int SpareDigits(string title)
    {
        if (!title.Contains('\u00B7', StringComparison.Ordinal))
        {
            return 0;
        }

        var digits = title.Reverse().TakeWhile(char.IsAsciiDigit).Count();
        return digits is > 0 and < 3 ? 3 - digits : 0;
    }
}

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Text;

namespace MessageFlow.App.Services;

public sealed record ProjectionLayoutResult(
    IReadOnlyList<string> Pages,
    double FontSize,
    double LineHeight,
    double TitleFontSize,
    double TitleLineHeight,
    double NumberFontSize,
    double IndicatorFontSize,
    Thickness RootMargin,
    bool IsPaginated,
    double StageWidth,
    double StageHeight,
    bool IsTitleOnlySlide,
    double MinimumReadableFontSize = 0,
    bool IsAtLargestFit = false,
    bool IsAtSmallestReadable = false)
{
    /// <summary>The single reference/title line shown at the top of every screen.</summary>
    public string HeaderText { get; init; } = string.Empty;

    /// <summary>Height of the header band; the footer band (page indicator) has the same height.</summary>
    public double HeaderBandHeight { get; init; }

    /// <summary>Height of the bottom band (page indicator). Zero for a song slide shown on one screen.</summary>
    public double FooterBandHeight { get; init; }

    /// <summary>The body size this screen asked for (base size x S/M/L/XL x A-/A+).</summary>
    public double BaseFontSize { get; init; }

    public ProjectionFitKind FitKind { get; init; }
}

/// <summary>How a screen of text was fitted.</summary>
public enum ProjectionFitKind
{
    /// <summary>Shown at the base size.</summary>
    Base,

    /// <summary>Reduced, just enough to fit on one screen, never below the readable minimum.</summary>
    Reduced,

    /// <summary>Too long for one screen at the readable minimum: cut into pages.</summary>
    Paged
}

/// <summary>
/// 1.0.13 projection rule, the same for sermons, Bible and songs (all values are fractions of the
/// projection window, so they hold at every resolution and DPI):
///   * margins: 4 % of the width left and right, 4 % of the height top and bottom;
///   * header: one reference/title line at the top, 4 % of the height, same place every time;
///     the footer (page indicator) is a band of the same height, so the text block is centred
///     on the screen;
///   * base text size (Medium): one line = 1/12 of the window height (line height 1.15 x size:
///     78 px text, 90 px lines on a 1080-line screen); short text stays at the base size;
///   * S / M / L / XL: 85 / 100 / 115 / 130 % of the base;
///   * text that would overflow is reduced just enough to fit, never below 65 % of the Medium
///     base (51 px on 1080 lines); below that it is cut into pages at sentence boundaries (song
///     lines for songs), shown at the largest size that needs no more pages.
/// </summary>
public static class ProjectionSizeRule
{
    public const double LinesPerScreen = 12;
    public const double LineHeightFactor = 1.15;
    public const double MinimumFactor = 0.65;
    public const double HeaderFraction = 0.04;
    public const double MarginXFraction = 0.04;
    public const double MarginYFraction = 0.04;

    /// <summary>Songs fill the screen: 3 % margins on every side.</summary>
    public const double SongMarginFraction = 0.03;

    /// <summary>A song line is at most 1/6 of the screen height, so a two-line chorus is not absurd.</summary>
    public const double SongLinesAtMost = 6;

    /// <summary>Largest song text size for a window of this height.</summary>
    public static double SongCapFontSize(double windowHeight) => windowHeight / SongLinesAtMost / LineHeightFactor;

    public static readonly IReadOnlyList<(string Key, double Factor)> Presets =
        [("S", 0.85), ("M", 1.00), ("L", 1.15), ("XL", 1.30)];

    /// <summary>Medium body size for a window of this height (device-independent units).</summary>
    public static double BaseFontSize(double windowHeight) => windowHeight / LinesPerScreen / LineHeightFactor;

    public static double MinimumFontSize(double windowHeight) => BaseFontSize(windowHeight) * MinimumFactor;

    public static double PresetFactor(string? key) =>
        Presets.FirstOrDefault(preset => string.Equals(preset.Key, key, StringComparison.OrdinalIgnoreCase)).Factor is var factor and > 0 ? factor : 1.0;
}

/// <summary>
/// Robust layout engine for projection screens.
/// Guarantees that every projected item (sermon paragraph, Bible verse, song section,
/// Brother Frank publication) fits entirely inside the projection window with safe margins,
/// zero overflow, zero clipping, and zero scrolling.
/// 
/// When text cannot fit on a single screen at the minimum readable font size, it splits
/// at sentence boundaries into consecutive continuation screens ("1 of 2", "2 of 2")
/// preserving the EXACT original text byte-for-byte.
/// </summary>
public static partial class ProjectionAutoFitEngine
{
    private readonly record struct LayoutKey(
        ProjectionContentType ContentType,
        string Title,
        string Subtitle,
        string Text,
        double Width,
        double Height,
        double Scale,
        bool IsTitleSlide,
        double SizePreset,
        int Weight,
        bool Italic);

    private const double EmergencyMinimumFontSize = 14;

    private const int MaxPagesBalancedTogether = 6;
    private const double PrecisionStep = 0.5;
    private const double SafetyBuffer = 8.0;

    private static readonly FontFamily DefaultFontFamily = new("Segoe UI");

    private const int LayoutCacheCapacity = 64;
    private const double MinimumWordFitFontSize = 8;
    private const int WordWidthCacheCapacity = 20000;

    [ThreadStatic]
    private static Dictionary<(string Word, int Weight), double>? wordWidthsAt100;

    [ThreadStatic]
    private static TextBlock? wordMeasuringBlock;

    /// <summary>
    /// Width of the widest whitespace-separated word of <paramref name="text"/> laid out on one
    /// line at <paramref name="fontSize"/>. Glyph widths scale with the size, so each word is
    /// measured once at 100 and cached.
    /// </summary>
    public static double WidestWordWidth(string text, FontWeight fontWeight, double fontSize)
    {
        var cache = wordWidthsAt100 ??= [];
        if (cache.Count > WordWidthCacheCapacity)
        {
            cache.Clear();
        }

        var weight = fontWeight.ToOpenTypeWeight() + (measuringItalic ? 10000 : 0);
        var widest = 0.0;
        foreach (var word in BreakingWhiteSpaceRegex().Split(text).Where(piece => piece.Length > 0))
        {
            if (!cache.TryGetValue((word, weight), out var width))
            {
                var block = wordMeasuringBlock ??= new TextBlock
                {
                    FontFamily = DefaultFontFamily,
                    FontSize = 100,
                    TextWrapping = TextWrapping.NoWrap
                };
                block.Text = word;
                block.FontWeight = fontWeight;
                block.FontStyle = measuringItalic ? FontStyles.Italic : FontStyles.Normal;
                block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width = block.DesiredSize.Width;
                cache[(word, weight)] = width;
            }

            widest = Math.Max(widest, width);
        }

        return widest * fontSize / 100;
    }

    [ThreadStatic]
    private static TextBlock? measuringBlock;

    /// <summary>Set only while the layout of an italic church-song slide is measured.</summary>
    [ThreadStatic]
    private static bool measuringItalic;

    [ThreadStatic]
    private static Dictionary<LayoutKey, ProjectionLayoutResult>? layoutCacheStorage;

    [ThreadStatic]
    private static Queue<LayoutKey>? layoutCacheOrderStorage;

    private static Dictionary<LayoutKey, ProjectionLayoutResult> layoutCache => layoutCacheStorage ??= [];

    private static Queue<LayoutKey> layoutCacheOrder => layoutCacheOrderStorage ??= new Queue<LayoutKey>();

    public static ProjectionLayoutResult CalculateLayout(
        ProjectionContentType contentType,
        string rawTitle,
        string rawSubtitle,
        string rawText,
        double windowWidth,
        double windowHeight,
        double dpiScaleX = 1.0,
        double dpiScaleY = 1.0,
        double operatorScaleMultiplier = 1.0,
        bool isTitleSlide = false,
        double sizePresetFactor = 1.0,
        FontWeight? weight = null,
        bool italic = false)
    {
        // Going back to a paragraph, or re-projecting it, reuses its layout instead of measuring
        // the text again. The layout depends only on these inputs.
        var key = new LayoutKey(contentType, rawTitle, rawSubtitle, rawText, windowWidth, windowHeight, operatorScaleMultiplier, isTitleSlide, sizePresetFactor,
            (weight ?? BodyWeight).ToOpenTypeWeight(), italic);
        if (layoutCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        ProjectionLayoutResult layout;
        try
        {
            measuringItalic = italic;
            layout = ComputeLayout(contentType, rawTitle, rawSubtitle, rawText, windowWidth, windowHeight, operatorScaleMultiplier * sizePresetFactor, weight ?? BodyWeight);
        }
        finally
        {
            measuringItalic = false;
        }

        if (layoutCacheOrder.Count >= LayoutCacheCapacity)
        {
            layoutCache.Remove(layoutCacheOrder.Dequeue());
        }

        layoutCache[key] = layout;
        layoutCacheOrder.Enqueue(key);
        return layout;
    }

    /// <summary>"Title · detail" (sermon paragraph label, song section); a Bible reference alone.</summary>
    public static string HeaderText(ProjectionContentType contentType, string title, string subtitle)
    {
        title = (title ?? string.Empty).Trim();
        subtitle = (subtitle ?? string.Empty).Trim();
        if (contentType == ProjectionContentType.Bible || subtitle.Length == 0)
        {
            return title;
        }

        return title.Length == 0 ? subtitle : $"{title}  \u00B7  {subtitle}";
    }

    private static ProjectionLayoutResult ComputeLayout(
        ProjectionContentType contentType,
        string rawTitle,
        string rawSubtitle,
        string rawText,
        double windowWidth,
        double windowHeight,
        double sizeMultiplier,
        FontWeight bodyWeight)
    {
        var isSong = contentType == ProjectionContentType.Song;

        // 1. The same margins, header and footer for sermons and Bible; songs use 3 % margins.
        var horizontalMargin = Math.Round(windowWidth * (isSong ? ProjectionSizeRule.SongMarginFraction : ProjectionSizeRule.MarginXFraction));
        var verticalMargin = Math.Round(windowHeight * (isSong ? ProjectionSizeRule.SongMarginFraction : ProjectionSizeRule.MarginYFraction));
        var rootMargin = new Thickness(horizontalMargin, verticalMargin, horizontalMargin, verticalMargin);
        var rootWidth = Math.Max(100, windowWidth - (horizontalMargin * 2));
        var rootHeight = Math.Max(100, windowHeight - (verticalMargin * 2));

        var header = HeaderText(contentType, rawTitle, rawSubtitle);
        var headerFontSize = Math.Max(12, windowHeight * ProjectionSizeRule.HeaderFraction);
        var headerLineHeight = headerFontSize * 1.2;
        var headerGap = Math.Round(windowHeight * 0.02);
        var headerBand = Math.Max(headerLineHeight, MeasureTextHeight(header, rootWidth, headerFontSize, headerLineHeight, FontWeights.SemiBold)) + headerGap;
        var indicatorFontSize = Math.Max(12, headerFontSize * 0.75);

        var stageWidth = rootWidth;
        var stageHeight = Math.Max(50, rootHeight - (2 * headerBand));
        var safeWidth = Math.Max(50, stageWidth - SafetyBuffer);
        var safeHeight = Math.Max(50, stageHeight - SafetyBuffer);

        // 2. Body text, exactly as stored (line breaks kept for songs only).
        var text = isSong ? NormalizeSongText(rawText) : NormalizeProseText(rawText);
        // French typography: the space before : ; ! ? » and after « may not break a line.
        text = FrenchTypography.KeepWithNeighbour(text);

        ProjectionLayoutResult Result(IReadOnlyList<string> pages, double fontSize, double baseSize, double minimum, ProjectionFitKind kind, bool atLargest, bool noFooter = false) =>
            new(
                Pages: pages,
                FontSize: fontSize,
                LineHeight: CalculateLineHeight(fontSize, contentType),
                TitleFontSize: headerFontSize,
                TitleLineHeight: headerLineHeight,
                NumberFontSize: 0,
                IndicatorFontSize: indicatorFontSize,
                RootMargin: rootMargin,
                IsPaginated: pages.Count > 1,
                StageWidth: stageWidth,
                StageHeight: noFooter ? stageHeight + headerBand : stageHeight,
                IsTitleOnlySlide: false,
                MinimumReadableFontSize: minimum,
                IsAtLargestFit: atLargest,
                IsAtSmallestReadable: fontSize <= minimum + 0.01)
            {
                HeaderText = header,
                HeaderBandHeight = headerBand,
                FooterBandHeight = noFooter ? 0 : headerBand,
                BaseFontSize = baseSize,
                FitKind = kind
            };

        var baseSize = Math.Floor(ProjectionSizeRule.BaseFontSize(windowHeight) * sizeMultiplier / PrecisionStep) * PrecisionStep;
        var readableMinimum = Math.Floor(ProjectionSizeRule.MinimumFontSize(windowHeight) / PrecisionStep) * PrecisionStep;
        if (string.IsNullOrWhiteSpace(text))
        {
            return Result([string.Empty], baseSize, baseSize, readableMinimum, ProjectionFitKind.Base, true);
        }

        // 3. A word wider than the stage would be broken in two by WPF: when even the readable
        // minimum is too large for the longest word, the minimum becomes the largest size at which
        // that word fits whole.
        var widestWordAt100 = WidestWordWidth(text, bodyWeight, 100);
        if (widestWordAt100 > 0 && safeWidth * 100 / widestWordAt100 < readableMinimum)
        {
            // Text typed without spaces ("song—Christreturneth!Hallelujah!Amen."): a line may end
            // right after an inner punctuation mark of a "word" too long for the line at the
            // readable minimum. Only an invisible break opportunity is added; every character stays.
            var opened = AllowBreaksInsideLongWords(text, safeWidth, readableMinimum);
            if (!ReferenceEquals(opened, text))
            {
                text = opened;
                widestWordAt100 = WidestWordWidth(text, bodyWeight, 100);
            }
        }

        var wordLimitedSize = widestWordAt100 > 0
            ? Math.Floor(safeWidth * 100 / widestWordAt100 / PrecisionStep) * PrecisionStep
            : double.MaxValue;
        var minimum = Math.Max(MinimumWordFitFontSize, Math.Min(readableMinimum, wordLimitedSize));
        var target = Math.Max(minimum, Math.Min(baseSize, wordLimitedSize));

        if (isSong)
        {
            // Songs fill the screen: the largest size at which the whole slide fits under the title
            // line (no footer band on a single screen), at most one line per sixth of the height.
            // Auto = that size; A- and S go below it; A+, L and XL never above it.
            var cap = Math.Floor(ProjectionSizeRule.SongCapFontSize(windowHeight) / PrecisionStep) * PrecisionStep;
            var fullHeight = Math.Max(50, rootHeight - headerBand - SafetyBuffer);
            // The song's own lines stay whole. A line that holds the whole slide back (too long for the
            // screen at the readable minimum, or keeping everything a quarter smaller than it could be)
            // wraps, at a word, never inside one.
            var ceiling = Math.Max(minimum, Math.Min(cap, wordLimitedSize));
            var whole = LargestSizeKeepingLines(text, safeWidth, fullHeight, minimum, ceiling, bodyWeight);
            var wrapped = FindMaxFittingFontSize(text, safeWidth, fullHeight, minimum, ceiling, bodyWeight, TextAlignment.Center, contentType);
            var fill = whole >= minimum && wrapped < whole * SongWrapGain ? whole : wrapped;
            if (fill >= minimum)
            {
                var factor = Math.Min(1, sizeMultiplier);
                var shown = Math.Max(minimum, Math.Floor(fill * factor / PrecisionStep) * PrecisionStep);
                var asked = fill * sizeMultiplier;
                return Result([text], shown, asked, minimum, factor >= 1 ? ProjectionFitKind.Base : ProjectionFitKind.Reduced, atLargest: sizeMultiplier >= 1, noFooter: true);
            }

            // Too long for one screen: pages, each as large as possible.
            target = Math.Max(minimum, Math.Min(cap, wordLimitedSize));
        }

        // 4. Base size, never larger.
        if (DoesTextFit(text, safeWidth, safeHeight, target, bodyWeight, TextAlignment.Center, contentType))
        {
            var larger = Math.Floor(target * 1.05 / PrecisionStep) * PrecisionStep;
            var canGrow = larger <= wordLimitedSize &&
                          DoesTextFit(text, safeWidth, safeHeight, larger, bodyWeight, TextAlignment.Center, contentType);
            return Result([text], target, baseSize, minimum, ProjectionFitKind.Base, !canGrow);
        }

        // 5. Reduced just enough to fit on one screen.
        var fitting = FindMaxFittingFontSize(text, safeWidth, safeHeight, minimum, target, bodyWeight, TextAlignment.Center, contentType);
        if (fitting >= minimum)
        {
            return Result([text], fitting, baseSize, minimum, ProjectionFitKind.Reduced, true);
        }

        // 6. Pages: as few as at the readable minimum, each shown at the largest size that needs
        // no more pages. Every page is cut at the size it is shown at.
        var pages = SplitIntoCleanPages(text, safeWidth, safeHeight, minimum, bodyWeight, TextAlignment.Center, contentType);
        if (!AllPagesFit(pages, safeWidth, safeHeight, minimum, bodyWeight, TextAlignment.Center, contentType))
        {
            // A single run that cannot be cut (a song line longer than a whole screen): shrink
            // below the minimum only as far as that run needs.
            var emergency = FindMaxFittingFontSizeForAllPages(pages, safeWidth, safeHeight, Math.Min(EmergencyMinimumFontSize, minimum), minimum, bodyWeight, TextAlignment.Center, contentType);
            return Result(pages, emergency, baseSize, minimum, ProjectionFitKind.Paged, true);
        }

        var pageCount = pages.Count;
        var low = minimum;
        var high = target;
        while (high - low > 1)
        {
            var size = Math.Floor((low + high) / 2 / PrecisionStep) * PrecisionStep;
            var candidate = SplitIntoCleanPages(text, safeWidth, safeHeight, size, bodyWeight, TextAlignment.Center, contentType);
            if (candidate.Count <= pageCount &&
                AllPagesFit(candidate, safeWidth, safeHeight, size, bodyWeight, TextAlignment.Center, contentType))
            {
                low = size;
                pages = candidate;
            }
            else
            {
                high = size;
            }
        }

        if (pages.Count > 1)
        {
            pages = BalancePages(text, pages, safeWidth, safeHeight, low, bodyWeight, TextAlignment.Center, contentType);
        }

        return Result(pages, low, baseSize, minimum, ProjectionFitKind.Paged, true);
    }

    /// <summary>A song line is wrapped only when that makes the slide at least this much larger.</summary>
    public const double SongWrapGain = 1.25;

    /// <summary>
    /// Largest size (half-point grid) at which every line of <paramref name="text"/> fits on one
    /// screen line and the whole block fits in the height; 0 when even <paramref name="minSize"/> does not.
    /// </summary>
    public static double LargestSizeKeepingLines(string text, double maxWidth, double maxHeight, double minSize, double maxSize, FontWeight fontWeight)
    {
        var block = new TextBlock
        {
            Text = text,
            FontFamily = DefaultFontFamily,
            FontWeight = fontWeight,
            FontStyle = measuringItalic ? FontStyles.Italic : FontStyles.Normal,
            TextWrapping = TextWrapping.NoWrap,
            TextAlignment = TextAlignment.Center
        };

        bool Fits(double size)
        {
            block.FontSize = size;
            block.LineHeight = size * ProjectionSizeRule.LineHeightFactor;
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return block.DesiredSize.Width <= maxWidth && block.DesiredSize.Height <= maxHeight;
        }

        var lowStep = (int)Math.Ceiling(minSize / PrecisionStep);
        var highStep = (int)Math.Floor(maxSize / PrecisionStep);
        if (highStep < lowStep || !Fits(lowStep * PrecisionStep))
        {
            return 0;
        }

        while (lowStep < highStep)
        {
            var mid = lowStep + ((highStep - lowStep + 1) / 2);
            if (Fits(mid * PrecisionStep))
            {
                lowStep = mid;
            }
            else
            {
                highStep = mid - 1;
            }
        }

        return lowStep * PrecisionStep;
    }

    /// <summary>One weight for the body text of sermons, Bible and songs.</summary>
    public static FontWeight BodyWeight => FontWeights.SemiBold;

    private static bool AllPagesFit(
        IReadOnlyList<string> pages,
        double maxWidth,
        double maxHeight,
        double fontSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        foreach (var page in pages)
        {
            if (!DoesTextFit(page, maxWidth, maxHeight, fontSize, fontWeight, alignment, contentType))
            {
                return false;
            }
        }

        return true;
    }

    public static double FindMaxFittingFontSize(
        string text,
        double maxWidth,
        double maxHeight,
        double minSize,
        double maxSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        if (!DoesTextFit(text, maxWidth, maxHeight, minSize, fontWeight, alignment, contentType))
        {
            return 0;
        }

        // Search on the half-point grid itself, so the size returned is the largest grid size
        // that fits (a plain bisection followed by a floor could lose up to half a point).
        var lowStep = (int)Math.Ceiling(minSize / PrecisionStep);
        var highStep = (int)Math.Floor(maxSize / PrecisionStep);
        if (highStep < lowStep || !DoesTextFit(text, maxWidth, maxHeight, lowStep * PrecisionStep, fontWeight, alignment, contentType))
        {
            return minSize;
        }

        while (lowStep < highStep)
        {
            var mid = lowStep + ((highStep - lowStep + 1) / 2);
            if (DoesTextFit(text, maxWidth, maxHeight, mid * PrecisionStep, fontWeight, alignment, contentType))
            {
                lowStep = mid;
            }
            else
            {
                highStep = mid - 1;
            }
        }

        return lowStep * PrecisionStep;
    }

    private static double FindMaxFittingFontSizeForAllPages(
        IReadOnlyList<string> pages,
        double maxWidth,
        double maxHeight,
        double minSize,
        double targetSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        if (AllPagesFit(pages, maxWidth, maxHeight, targetSize, fontWeight, alignment, contentType))
        {
            return targetSize;
        }

        var low = minSize;
        var high = targetSize;

        while (high - low > PrecisionStep)
        {
            var mid = low + ((high - low) / 2.0);
            if (AllPagesFit(pages, maxWidth, maxHeight, mid, fontWeight, alignment, contentType))
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return Math.Floor(low / PrecisionStep) * PrecisionStep;
    }

    public static bool DoesTextFit(
        string text,
        double maxWidth,
        double maxHeight,
        double fontSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        if (maxWidth <= 0 || maxHeight <= 0 || fontSize <= 0)
        {
            return false;
        }

        // One measuring block per thread: pagination measures hundreds of candidates and a new
        // TextBlock each time was most of the cost of switching paragraphs.
        var tb = measuringBlock ??= new TextBlock
        {
            FontFamily = DefaultFontFamily,
            TextWrapping = TextWrapping.Wrap
        };
        tb.Text = text;
        tb.FontWeight = fontWeight;
        tb.FontStyle = measuringItalic ? FontStyles.Italic : FontStyles.Normal;
        tb.FontSize = fontSize;
        tb.LineHeight = CalculateLineHeight(fontSize, contentType);
        tb.TextAlignment = alignment;
        tb.Measure(new Size(maxWidth, double.PositiveInfinity));

        // A word wider than the line is still "inside" the wrapped block, broken in two;
        // only text whose every word fits whole on a line counts as fitting.
        return tb.DesiredSize.Width <= maxWidth &&
               tb.DesiredSize.Height <= maxHeight &&
               WidestWordWidth(text, fontWeight, fontSize) <= maxWidth;
    }

    private static double MeasureTextHeight(
        string text,
        double maxWidth,
        double fontSize,
        double lineHeight,
        FontWeight fontWeight)
    {
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0 || fontSize <= 0)
        {
            return 0;
        }

        var tb = new TextBlock
        {
            Text = text,
            FontFamily = DefaultFontFamily,
            FontWeight = fontWeight,
            FontSize = fontSize,
            LineHeight = lineHeight,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

        tb.Measure(new Size(maxWidth, double.PositiveInfinity));
        return tb.DesiredSize.Height;
    }

    public static double CalculateLineHeight(double fontSize, ProjectionContentType contentType) =>
        fontSize * ProjectionSizeRule.LineHeightFactor;

    /// <summary>
    /// Partitions text into pages at sentence boundaries (song lines for songs), using clause and
    /// then word boundaries only for a sentence too long for a page on its own.
    /// Preserves exact characters without alteration or omission.
    /// </summary>
    public static List<string> SplitIntoCleanPages(
        string text,
        double maxWidth,
        double maxHeight,
        double fontSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        var units = contentType == ProjectionContentType.Song
            ? ExtractSongUnits(text)
            : ExtractSentenceUnits(text);

        bool Fits(int start, int count) =>
            DoesTextFit(Join(units, start, count).Trim(), maxWidth, maxHeight, fontSize, fontWeight, alignment, contentType);

        var pages = new List<string>();
        var index = 0;
        while (index < units.Count)
        {
            if (!Fits(index, 1))
            {
                // One unit alone is too tall or wide: replace it by its clauses (or words) and retry.
                var pieces = SubdivideOversizedUnit(units[index]);
                if (pieces.Count > 1)
                {
                    units.RemoveAt(index);
                    units.InsertRange(index, pieces);
                    continue;
                }

                // A single word longer than the stage: it gets a page of its own and the final
                // font-size verification shrinks it until it fits.
                AddPage(pages, units[index]);
                index++;
                continue;
            }

            // Largest run of whole units that fits: grow exponentially, then binary-search.
            // Taller text never fits where shorter text did not, so the search is exact.
            var fitting = 1;
            var step = 1;
            while (index + fitting < units.Count && Fits(index, Math.Min(units.Count - index, fitting + step)))
            {
                fitting = Math.Min(units.Count - index, fitting + step);
                step *= 2;
            }

            var low = fitting;
            var high = Math.Min(units.Count - index, fitting + step);
            while (high - low > 1)
            {
                var mid = (low + high) / 2;
                if (Fits(index, mid))
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            AddPage(pages, Join(units, index, low));
            index += low;
        }

        return pages.Count > 0 ? pages : [text];
    }

    /// <summary>
    /// The page cut fills every page but the last as far as it can, which can leave one or two
    /// lines on the last page. Cutting into the same number of pages at the smallest stage height
    /// that needs no extra page fills the pages evenly; every page still fits the real stage, and
    /// the text is cut exactly as before (same rules, same characters). Long paragraphs keep their
    /// full pages and balance only the last two.
    /// </summary>
    private static List<string> BalancePages(
        string text,
        List<string> pages,
        double maxWidth,
        double maxHeight,
        double fontSize,
        FontWeight fontWeight,
        TextAlignment alignment,
        ProjectionContentType contentType)
    {
        var keep = pages.Count > MaxPagesBalancedTogether ? pages.Count - 2 : 0;
        var balancedText = keep == 0 ? text : string.Join(" ", pages.Skip(keep));
        var count = pages.Count - keep;
        var best = pages.Skip(keep).ToList();

        var low = maxHeight / count;
        var high = maxHeight;
        for (var attempt = 0; attempt < 7 && high - low > 2; attempt++)
        {
            var height = (low + high) / 2;
            var candidate = SplitIntoCleanPages(balancedText, maxWidth, height, fontSize, fontWeight, alignment, contentType);
            if (candidate.Count <= count)
            {
                best = candidate;
                high = height;
            }
            else
            {
                low = height;
            }
        }

        return [.. pages.Take(keep), .. best];
    }

    private static string Join(List<string> units, int start, int count)
    {
        if (count == 1)
        {
            return units[start];
        }

        var builder = new StringBuilder();
        for (var i = start; i < start + count; i++)
        {
            builder.Append(units[i]);
        }

        return builder.ToString();
    }

    private static void AddPage(List<string> pages, string page)
    {
        var trimmed = page.Trim();
        if (trimmed.Length > 0)
        {
            pages.Add(trimmed);
        }
    }

    /// <summary>
    /// Extracts sentence-level units from prose text.
    /// Each unit retains its trailing punctuation and whitespace.
    /// </summary>
    private static List<string> ExtractSentenceUnits(string text)
    {
        var units = new List<string>();
        var pattern = SentenceDelimiterRegex();
        var matches = pattern.Matches(text);

        var lastIndex = 0;
        foreach (Match match in matches)
        {
            var endIndex = match.Index + match.Length;
            var sentence = text[lastIndex..endIndex];
            if (!string.IsNullOrEmpty(sentence))
            {
                units.Add(sentence);
            }
            lastIndex = endIndex;
        }

        if (lastIndex < text.Length)
        {
            var remaining = text[lastIndex..];
            if (!string.IsNullOrEmpty(remaining))
            {
                units.Add(remaining);
            }
        }

        return units;
    }

    /// <summary>
    /// Extracts lines/stanzas for songs.
    /// </summary>
    private static List<string> ExtractSongUnits(string text)
    {
        var units = new List<string>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var suffix = i < lines.Length - 1 ? "\n" : string.Empty;
            units.Add(line + suffix);
        }
        return units;
    }

    /// <summary>
    /// Subdivides an oversized sentence into clause-level units (semicolons, colons, dashes, commas),
    /// or into words when it has no clause boundary.
    /// </summary>
    private static List<string> SubdivideOversizedUnit(string unit)
    {
        var result = new List<string>();
        var pattern = ClauseDelimiterRegex();
        var matches = pattern.Matches(unit);

        var lastIndex = 0;
        foreach (Match match in matches)
        {
            var endIndex = match.Index + match.Length;
            var clause = unit[lastIndex..endIndex];
            if (!string.IsNullOrEmpty(clause))
            {
                result.Add(clause);
            }
            lastIndex = endIndex;
        }

        if (lastIndex < unit.Length)
        {
            var remaining = unit[lastIndex..];
            if (!string.IsNullOrEmpty(remaining))
            {
                result.Add(remaining);
            }
        }

        // If no clause delimiters existed (one massive uninterrupted clause), split by words.
        // A clause that is still too long is subdivided again by the caller, down to words.
        if (result.Count <= 1)
        {
            result.Clear();
            var trailing = unit[unit.TrimEnd().Length..];
            var words = unit.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < words.Length; i++)
            {
                // The last word keeps the unit's own trailing space or line break, so it is not
                // glued to the first word of the next unit.
                result.Add(i < words.Length - 1 ? words[i] + " " : words[i].TrimEnd() + trailing);
            }
        }

        return result;
    }

    /// <summary>Invisible line-break opportunity (zero-width space); never shown, never a character of the text.</summary>
    public const char BreakOpportunity = '​';

    /// <summary>The text exactly as stored: the projected pages without the invisible break opportunities.</summary>
    public static string WithoutBreakOpportunities(string text) =>
        text.Contains(BreakOpportunity, StringComparison.Ordinal)
            ? text.Replace(BreakOpportunity.ToString(), string.Empty, StringComparison.Ordinal)
            : text;

    /// <summary>
    /// In every whitespace-separated "word" wider than <paramref name="maxWidth"/> at
    /// <paramref name="fontSize"/>, allows a line break right after an inner punctuation mark
    /// (! . — , ; : ?) followed by a letter, not between two digits (3.5, 12:30). Returns the same
    /// instance when nothing changes.
    /// </summary>
    internal static string AllowBreaksInsideLongWords(string text, double maxWidth, double fontSize)
    {
        StringBuilder? builder = null;
        var position = 0;
        foreach (Match word in WordRegex().Matches(text))
        {
            if (WidestWordWidth(word.Value, BodyWeight, fontSize) <= maxWidth)
            {
                continue;
            }

            builder ??= new StringBuilder(text.Length + 16);
            builder.Append(text, position, word.Index - position);
            var value = word.Value;
            for (var i = 0; i < value.Length; i++)
            {
                builder.Append(value[i]);
                if (i < value.Length - 1 &&
                    "!.—,;:?".Contains(value[i]) &&
                    !(i > 0 && char.IsDigit(value[i - 1]) && char.IsDigit(value[i + 1])) &&
                    !"!.—,;:?\"'»)]}".Contains(value[i + 1]))
                {
                    builder.Append(BreakOpportunity);
                }
            }

            position = word.Index + word.Length;
        }

        if (builder is null)
        {
            return text;
        }

        builder.Append(text, position, text.Length - position);
        return builder.ToString();
    }

    public static string NormalizeProseText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text
            .Replace("\r\n", " ", StringComparison.Ordinal)
            .Replace('\r', ' ')
            .Replace('\n', ' ');

        return MultipleWhitespaceRegex().Replace(normalized.Trim(), " ");
    }

    public static string NormalizeSongText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

        var lines = normalized
            .Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line));

        return string.Join("\n", lines);
    }

    // Sentence, clause and word boundaries are breaking whitespace only: a no-break space
    // (French typography before : ; ! ? » and after «) never ends a unit or a page.
    [GeneratedRegex("""(?<=[.!?]["'\)\]}]?)[^\S\u00A0\u202F]+""")]
    private static partial Regex SentenceDelimiterRegex();

    [GeneratedRegex(@"(?<=[;:,—]|--)[^\S\u00A0\u202F]+")]
    private static partial Regex ClauseDelimiterRegex();

    [GeneratedRegex(@"[^\S\u00A0\u202F]+")]
    private static partial Regex MultipleWhitespaceRegex();

    // A zero-width space is a break opportunity too (see AllowBreaksInsideLongWords).
    [GeneratedRegex(@"(?:[^\S\u00A0\u202F]|\u200B)+")]
    private static partial Regex BreakingWhiteSpaceRegex();

    [GeneratedRegex(@"[^\s\u200B]+")]
    private static partial Regex WordRegex();
}

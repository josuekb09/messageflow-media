using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App.ChurchSongs;

/// <summary>
/// 1.0.13 F5: the editor's preview of a slide. It is laid out by the projector's own engine at the
/// projector's size, with the same frame as ProjectWindow (title line, words centred, page line).
/// </summary>
public sealed class SongSlideStage : Grid
{
    private readonly ThemeBackdrop backdrop = new();
    private readonly Grid frame = new();
    private readonly TextBlock title = Block(VerticalAlignment.Top, TextAlignment.Center);
    private readonly TextBlock words = Block(VerticalAlignment.Center, TextAlignment.Center);
    private readonly TextBlock page = Block(VerticalAlignment.Bottom, TextAlignment.Center);
    private string songTitle = string.Empty;
    private string text = string.Empty;
    private ChurchSlideStyle style = ChurchSlideStyle.Default;

    public SongSlideStage()
    {
        ClipToBounds = true;
        frame.RowDefinitions.Add(new RowDefinition());
        frame.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        frame.RowDefinitions.Add(new RowDefinition());
        SetRow(words, 1);
        SetRow(page, 2);
        frame.Children.Add(title);
        frame.Children.Add(words);
        frame.Children.Add(page);
        Children.Add(backdrop);
        Children.Add(frame);
        SizeChanged += (_, _) => Refresh();
    }

    /// <summary>The text size the operator asked for the next slide (A-, A+): the projector will use it too.</summary>
    public double OperatorScale { get; set; } = 1;

    /// <summary>More than 1 when the slide needs several screens.</summary>
    public int PageCount { get; private set; } = 1;

    public void Show(string newTitle, string newText, ChurchSlideStyle newStyle)
    {
        (songTitle, text, style) = (newTitle, newText, newStyle);
        Refresh();
    }

    public void Refresh()
    {
        if (ActualWidth < 100 || ActualHeight < 100)
        {
            return;
        }

        // Without a theme the projector uses the plain screen of the program's appearance, black or white.
        var look = SongSlideLook.ThemeOf(style) is { } theme ? ThemeLook.Resolve(theme) : null;
        backdrop.Visibility = look is null ? Visibility.Collapsed : Visibility.Visible;
        SetResourceReference(BackgroundProperty, "ProjectionBackgroundBrush");
        if (look is not null)
        {
            backdrop.Apply(look);
        }

        var layout = ProjectionAutoFitEngine.CalculateLayout(
            ProjectionContentType.Song, songTitle, string.Empty, text, ActualWidth, ActualHeight,
            operatorScaleMultiplier: OperatorScale, slideSizeFactor: style.Size, weight: SongSlideLook.Weight(style), italic: style.Italic);
        frame.Margin = layout.RootMargin;
        frame.RowDefinitions[0].Height = new GridLength(layout.HeaderBandHeight);
        frame.RowDefinitions[2].Height = new GridLength(layout.FooterBandHeight);
        title.Text = layout.HeaderText;
        title.FontSize = layout.TitleFontSize;
        title.LineHeight = layout.TitleLineHeight;
        title.MaxWidth = layout.TitleWidth;
        title.Foreground = look?.TextBrush ?? (Brush)FindResource("ProjectionTitleBrush");
        words.Text = layout.Pages[0];
        words.FontSize = layout.FontSize;
        words.LineHeight = layout.LineHeight;
        words.FontWeight = SongSlideLook.Weight(style);
        words.FontStyle = style.Italic ? FontStyles.Italic : FontStyles.Normal;
        words.TextAlignment = SongSlideLook.Alignment(style);
        words.Foreground = SongSlideLook.TextBrush(style) ?? look?.TextBrush ?? (Brush)FindResource("ProjectionTextBrush");
        PageCount = layout.Pages.Count;
        page.FontSize = layout.IndicatorFontSize;
        page.Foreground = look?.TextBrush ?? (Brush)FindResource("ProjectionIndicatorBrush");
        page.Text = PageCount > 1 ? Loc.F("Projection_PageIndicator", 1, PageCount) : string.Empty;
        backdrop.TextArea = new Rect(layout.RootMargin.Left, layout.RootMargin.Top, layout.StageWidth, Math.Max(10, ActualHeight - (2 * layout.RootMargin.Top)));
    }

    private static TextBlock Block(VerticalAlignment vertical, TextAlignment alignment) => new()
    {
        FontFamily = new FontFamily("Segoe UI"),
        FontWeight = ProjectionAutoFitEngine.BodyWeight,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = alignment,
        VerticalAlignment = vertical,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
}

/// <summary>What a slide's style means in WPF, for the projector and the preview alike.</summary>
public static class SongSlideLook
{
    /// <summary>"Bold" is the weight of every other text; without it, semi-bold (600): never thin.</summary>
    public static FontWeight Weight(ChurchSlideStyle? style) => style is { Bold: false } ? FontWeights.SemiBold : ProjectionAutoFitEngine.BodyWeight;

    public static TextAlignment Alignment(ChurchSlideStyle? style) => style?.Align switch
    {
        "left" => TextAlignment.Left,
        "right" => TextAlignment.Right,
        _ => TextAlignment.Center
    };

    public static SolidColorBrush? TextBrush(ChurchSlideStyle? style) =>
        ThemeColors.TryParse(style?.TextColor, out var color) ? ThemeColors.Frozen(new SolidColorBrush(color)) : null;

    /// <summary>The slide's own background, else the one chosen for all songs (null = black).</summary>
    public static ProjectionTheme? ThemeOf(ChurchSlideStyle? style) =>
        (style?.ThemeId is { } id ? ProjectionThemeService.Instance.Find(id) : null) ?? ProjectionThemeService.Instance.LibraryTheme;

    /// <summary>The chosen text colour can be read on the chosen background.</summary>
    public static bool IsReadable(ChurchSlideStyle style)
    {
        if (!ThemeColors.TryParse(style.TextColor, out var color))
        {
            return true;
        }

        var behind = ThemeOf(style) is { } theme
            ? ThemeLook.Resolve(theme).Samples
            : [(Application.Current?.TryFindResource("ProjectionBackgroundBrush") as SolidColorBrush)?.Color ?? Colors.Black];
        return ThemeColors.WorstContrast(color, behind) >= ThemeColors.MinimumContrast;
    }
}

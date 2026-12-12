using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using MessageFlow.App.FreePages;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>What a theme looks like once resolved: brushes, text colour and its contrast.</summary>
public sealed record ThemeLook(
    Brush Background,
    Brush? Veil,
    ThemeMotif? Motif,
    MotifPlacement Placement,
    Color TextColor,
    bool TextColorIsAutomatic,
    double WorstContrast,
    FontFamily FontFamily,
    double MarginPercent)
{
    public bool MeetsContrast => WorstContrast >= ThemeColors.MinimumContrast;

    /// <summary>Colours read from the background (gradient steps, picture cells under the veil).</summary>
    public IReadOnlyList<Color> Samples { get; init; } = [Colors.Black];

    public SolidColorBrush TextBrush => ThemeColors.Frozen(new SolidColorBrush(TextColor));

    /// <summary>The default projection: black screen, white text, Segoe UI.</summary>
    public static ThemeLook Default { get; } = new(
        Brushes.Black, null, null, MotifPlacement.Corners, Colors.White, true, 21, new FontFamily("Segoe UI"), 6);

    public static ThemeLook Resolve(ProjectionTheme? theme, ProjectionThemeService? service = null)
    {
        if (theme is null)
        {
            return Default;
        }

        Brush background;
        Brush? veil = null;
        List<Color> samples;
        switch (theme.Background)
        {
            case ThemeBackgroundKind.Gradient when ThemeGradients.Find(theme.GradientId) is { } gradient:
                background = gradient.CreateBrush();
                samples = SampleGradient(gradient);
                break;
            case ThemeBackgroundKind.Image when (service ?? ProjectionThemeService.Instance).ImagePath(theme) is { } path && File.Exists(path):
                var picture = FreePageStage.LoadImage(path);
                if (picture is null)
                {
                    goto default;
                }

                background = ThemeColors.Frozen(new ImageBrush(picture) { Stretch = Stretch.UniformToFill });
                var overlay = Math.Clamp(theme.ImageOverlay, -0.85, 0.85);
                var veilColor = overlay < 0 ? Colors.Black : Colors.White;
                veil = ThemeColors.Frozen(new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Abs(overlay) * 255), veilColor.R, veilColor.G, veilColor.B)));
                samples = SamplePicture(picture).Select(color => ThemeColors.Blend(color, veilColor, Math.Abs(overlay))).ToList();
                break;
            default:
                var solid = theme.Background == ThemeBackgroundKind.Solid ? ThemePalette.Find(theme.SolidColor) : ThemePalette.Colors[0];
                background = solid.Brush;
                samples = [solid.Color];
                break;
        }

        var automatic = !ThemeColors.TryParse(theme.TextColor, out var chosen);
        if (!automatic && ThemeColors.WorstContrast(chosen, samples) < ThemeColors.MinimumContrast)
        {
            // Never project text that is hard to read: a chosen colour below WCAG AA falls back to automatic.
            automatic = true;
        }

        var text = automatic ? ThemeColors.AutoText(samples) : chosen;
        return new ThemeLook(
            background,
            veil,
            ThemeMotifs.Find(theme.MotifId),
            theme.MotifPlacement,
            text,
            automatic,
            ThemeColors.WorstContrast(text, samples),
            new FontFamily(string.IsNullOrWhiteSpace(theme.FontFamily) ? "Segoe UI" : theme.FontFamily),
            Math.Clamp(theme.MarginPercent, 4, 18))
        {
            Samples = samples
        };
    }

    private static List<Color> SampleGradient(ThemeGradient gradient)
    {
        var samples = new List<Color>();
        for (var i = 0; i < gradient.Stops.Count - 1; i++)
        {
            for (var step = 0; step < 4; step++)
            {
                samples.Add(ThemeColors.Blend(gradient.Stops[i], gradient.Stops[i + 1], step / 4.0));
            }
        }

        samples.Add(gradient.Stops[^1]);
        return samples;
    }

    /// <summary>Average colour of each cell of an 8 x 6 grid over the picture.</summary>
    private static List<Color> SamplePicture(BitmapSource picture)
    {
        const int columns = 8;
        const int rows = 6;
        var scaled = new TransformedBitmap(picture, new ScaleTransform(
            Math.Min(1, 64.0 / picture.PixelWidth), Math.Min(1, 48.0 / picture.PixelHeight)));
        var bgra = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        var width = bgra.PixelWidth;
        var height = bgra.PixelHeight;
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);

        var samples = new List<Color>();
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                long r = 0, g = 0, b = 0, count = 0;
                for (var y = row * height / rows; y < Math.Max((row * height / rows) + 1, (row + 1) * height / rows); y++)
                {
                    for (var x = column * width / columns; x < Math.Max((column * width / columns) + 1, (column + 1) * width / columns); x++)
                    {
                        var index = ((Math.Min(y, height - 1) * width) + Math.Min(x, width - 1)) * 4;
                        b += pixels[index];
                        g += pixels[index + 1];
                        r += pixels[index + 2];
                        count++;
                    }
                }

                samples.Add(Color.FromRgb((byte)(r / count), (byte)(g / count), (byte)(b / count)));
            }
        }

        return samples;
    }
}

/// <summary>
/// Draws a theme's background, picture veil and motifs. Motifs are clipped so they never pass
/// behind the text area given in <see cref="TextArea"/>.
/// </summary>
public sealed class ThemeBackdrop : Grid
{
    private readonly Border background = new();
    private readonly Border veil = new();
    private readonly Canvas motifs = new() { IsHitTestVisible = false };
    private ThemeLook look = ThemeLook.Default;
    private Rect? textArea;

    public ThemeBackdrop()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Children.Add(background);
        Children.Add(veil);
        Children.Add(motifs);
        SizeChanged += (_, _) => DrawMotifs();
        Apply(ThemeLook.Default);
    }

    public ThemeLook Look => look;

    /// <summary>Where the drawings were placed by the last layout (for checks and tests).</summary>
    public IReadOnlyList<Rect> MotifBounds => motifBounds;

    private readonly List<Rect> motifBounds = [];

    /// <summary>
    /// Size of one drawing: large enough to be seen from the back of the hall (a fifth of the
    /// short side in the corners, a quarter as a watermark), yet light enough to stay discreet.
    /// </summary>
    public static double MotifSize(MotifPlacement placement, double width, double height) =>
        Math.Min(width, height) * (placement == MotifPlacement.Watermark ? 0.26 : 0.20);

    private static double Inset(double width, double height) => Math.Min(width, height) * 0.035;

    private static double Gap(double width, double height) => Math.Min(width, height) * 0.02;

    /// <summary>
    /// Space the text must leave from the edge (across or down) so a drawing of full size fits in
    /// its corner without touching the words.
    /// </summary>
    public static double MotifBand(MotifPlacement placement, double width, double height) =>
        Inset(width, height) + MotifSize(placement, width, height) + Gap(width, height);

    /// <summary>Where text is drawn, in this control's coordinates; motifs stay out of it.</summary>
    public Rect? TextArea
    {
        get => textArea;
        set
        {
            if (textArea != value)
            {
                textArea = value;
                DrawMotifs();
            }
        }
    }

    public void Apply(ThemeLook newLook)
    {
        look = newLook;
        background.Background = look.Background;
        veil.Background = look.Veil;
        veil.Visibility = look.Veil is null ? Visibility.Collapsed : Visibility.Visible;
        DrawMotifs();
    }

    private void DrawMotifs()
    {
        motifs.Children.Clear();
        motifBounds.Clear();
        motifs.Clip = null;
        if (look.Motif is null || ActualWidth < 20 || ActualHeight < 20)
        {
            return;
        }

        var shortSide = Math.Min(ActualWidth, ActualHeight);
        var stroke = ThemeColors.Frozen(new SolidColorBrush(look.TextColor));
        var inset = Inset(ActualWidth, ActualHeight);
        var gap = Gap(ActualWidth, ActualHeight);
        var target = MotifSize(look.Placement, ActualWidth, ActualHeight);

        // Below this a drawing is too small to be recognised on a projector: it is left out
        // rather than shown as a speck (sermons, Bible and songs keep their own fit).
        var minimum = shortSide * 0.12;

        // Room left in a corner: the square must end before the text starts, across or down.
        var area = textArea is { IsEmpty: false } known ? known : new Rect(ActualWidth / 2, ActualHeight / 2, 0, 0);
        var topLeftRoom = Math.Max(area.Left, area.Top) - inset - gap;
        var bottomRightRoom = Math.Max(ActualWidth - area.Right, ActualHeight - area.Bottom) - inset - gap;

        if (look.Placement == MotifPlacement.Watermark)
        {
            var size = Math.Min(target, bottomRightRoom);
            if (size >= minimum)
            {
                AddMotif(ActualWidth - size - inset, ActualHeight - size - inset, size, WatermarkOpacity, mirror: false, stroke);
            }
        }
        else
        {
            var first = Math.Min(target, topLeftRoom);
            if (first >= minimum)
            {
                AddMotif(inset, inset, first, CornerOpacity, mirror: false, stroke);
            }

            var second = Math.Min(target, bottomRightRoom);
            if (second >= minimum)
            {
                AddMotif(ActualWidth - second - inset, ActualHeight - second - inset, second, CornerOpacity, mirror: true, stroke);
            }
        }

        // Safety net: even a rounding error cannot draw a stroke over the words.
        if (textArea is { IsEmpty: false } words)
        {
            var padding = shortSide * 0.015;
            var keepOut = new Rect(words.X - padding, words.Y - padding, words.Width + (2 * padding), words.Height + (2 * padding));
            motifs.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)), new RectangleGeometry(keepOut));
        }
    }

    /// <summary>Strokes in the text colour at this opacity: clearly seen, never competing with the words.</summary>
    public const double CornerOpacity = 0.38;

    public const double WatermarkOpacity = 0.30;

    /// <summary>The second corner shows the drawing mirrored, so wheat, grapes and doves stay upright.</summary>
    private void AddMotif(double left, double top, double size, double opacity, bool mirror, Brush stroke)
    {
        motifBounds.Add(new Rect(left, top, size, size));
        var path = new System.Windows.Shapes.Path
        {
            Data = look.Motif!.Geometry,
            Stroke = stroke,
            StrokeThickness = Math.Max(2, size / 40),
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Stretch = Stretch.Uniform,
            Width = size,
            Height = size,
            Opacity = opacity,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = mirror ? new ScaleTransform(-1, 1) : Transform.Identity
        };
        Canvas.SetLeft(path, left);
        Canvas.SetTop(path, top);
        motifs.Children.Add(path);
    }
}

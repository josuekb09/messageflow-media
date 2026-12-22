using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>One colour of the projection palette.</summary>
public sealed record PaletteColor(string Key, string NameKey, Color Color)
{
    public SolidColorBrush Brush => ThemeColors.Frozen(new SolidColorBrush(Color));
}

/// <summary>The eight background colours offered to the operator.</summary>
public static class ThemePalette
{
    public const string BlackKey = "black";

    public static IReadOnlyList<PaletteColor> Colors { get; } =
    [
        new(BlackKey, "Color_Black", Color.FromRgb(0x00, 0x00, 0x00)),
        new("white", "Color_White", Color.FromRgb(0xFF, 0xFF, 0xFF)),
        new("cream", "Color_Cream", Color.FromRgb(0xF4, 0xEC, 0xD8)),
        new("navy", "Color_Navy", Color.FromRgb(0x13, 0x1F, 0x3B)),
        new("green", "Color_DeepGreen", Color.FromRgb(0x1C, 0x38, 0x2C)),
        new("burgundy", "Color_Burgundy", Color.FromRgb(0x5A, 0x1A, 0x2A)),
        new("orange", "Color_SoftOrange", Color.FromRgb(0xEE, 0xB4, 0x86)),
        new("slate", "Color_Slate", Color.FromRgb(0x38, 0x43, 0x4F))
    ];

    public static PaletteColor Find(string? key) =>
        Colors.FirstOrDefault(color => string.Equals(color.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Colors[0];
}

/// <summary>A soft two- or three-colour gradient.</summary>
public sealed record ThemeGradient(string Id, string NameKey, double Angle, IReadOnlyList<Color> Stops)
{
    public LinearGradientBrush CreateBrush()
    {
        var radians = Angle * Math.PI / 180;
        var dx = Math.Cos(radians) / 2;
        var dy = Math.Sin(radians) / 2;
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5 - dx, 0.5 - dy),
            EndPoint = new Point(0.5 + dx, 0.5 + dy)
        };
        for (var i = 0; i < Stops.Count; i++)
        {
            brush.GradientStops.Add(new GradientStop(Stops[i], Stops.Count == 1 ? 0 : (double)i / (Stops.Count - 1)));
        }

        return ThemeColors.Frozen(brush);
    }
}

public static class ThemeGradients
{
    public static IReadOnlyList<ThemeGradient> All { get; } =
    [
        new("dawn", "Gradient_Dawn", 90, [Color.FromRgb(0x1B, 0x26, 0x45), Color.FromRgb(0x5B, 0x4B, 0x6B), Color.FromRgb(0x9C, 0x5F, 0x48)]),
        new("evening", "Gradient_Evening", 120, [Color.FromRgb(0x10, 0x16, 0x2B), Color.FromRgb(0x4A, 0x1C, 0x2E)]),
        new("forest", "Gradient_Forest", 100, [Color.FromRgb(0x12, 0x2A, 0x22), Color.FromRgb(0x2E, 0x45, 0x3E)]),
        new("parchment", "Gradient_Parchment", 110, [Color.FromRgb(0xF7, 0xF0, 0xDE), Color.FromRgb(0xE6, 0xD6, 0xB4)]),
        new("sky", "Gradient_Sky", 90, [Color.FromRgb(0xF4, 0xF8, 0xFC), Color.FromRgb(0xD3, 0xE2, 0xF0)]),
        new("night", "Gradient_Night", 135, [Color.FromRgb(0x05, 0x07, 0x10), Color.FromRgb(0x1D, 0x2A, 0x44)])
    ];

    public static ThemeGradient? Find(string? id) =>
        All.FirstOrDefault(gradient => string.Equals(gradient.Id, id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Relative luminance and contrast ratio as defined by WCAG 2.x.</summary>
public static class ThemeColors
{
    /// <summary>WCAG AA for normal text. Projected text is always large, but we keep the stricter rule.</summary>
    public const double MinimumContrast = 4.5;

    public static readonly Color LightText = Color.FromRgb(0xFF, 0xFF, 0xFF);
    public static readonly Color DarkText = Color.FromRgb(0x00, 0x00, 0x00);

    public static T Frozen<T>(T freezable) where T : Freezable
    {
        if (freezable.CanFreeze)
        {
            freezable.Freeze();
        }

        return freezable;
    }

    public static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }

    public static double Contrast(Color a, Color b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>The lowest contrast of the text colour over every sampled background colour.</summary>
    public static double WorstContrast(Color text, IReadOnlyList<Color> background) =>
        background.Count == 0 ? Contrast(text, Colors.Black) : background.Min(color => Contrast(text, color));

    /// <summary>Pure white or pure black, whichever reads better over the whole background.</summary>
    public static Color AutoText(IReadOnlyList<Color> background) =>
        WorstContrast(LightText, background) >= WorstContrast(DarkText, background) ? LightText : DarkText;

    public static Color Blend(Color under, Color over, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(under.R + ((over.R - under.R) * amount)),
            (byte)Math.Round(under.G + ((over.G - under.G) * amount)),
            (byte)Math.Round(under.B + ((over.B - under.B) * amount)));
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static bool TryParse(string? text, out Color color)
    {
        color = Colors.White;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var hex = text.Trim().TrimStart('#');
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        color = Color.FromRgb((byte)(value >> 16), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
        return true;
    }
}

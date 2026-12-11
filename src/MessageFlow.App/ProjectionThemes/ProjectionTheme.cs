using System.Text.Json.Serialization;

namespace MessageFlow.App.ProjectionThemes;

public enum ThemeBackgroundKind
{
    Solid = 0,
    Gradient = 1,
    Image = 2
}

public enum MotifPlacement
{
    /// <summary>Two small drawings in opposite corners.</summary>
    Corners = 0,

    /// <summary>One larger, fainter drawing in the bottom-right corner.</summary>
    Watermark = 1
}

/// <summary>
/// A projection look: background, optional line-art motif, font, text colour and margins.
/// Built-in themes are defined in code; the operator's own themes are saved as JSON in the
/// MessageFlow user-content folder. Nothing here is ever written to the library database.
/// </summary>
public sealed record ProjectionTheme
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary>Name of an operator theme. Built-in themes are named through <see cref="NameKey"/>.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Localization key of a built-in theme's name.</summary>
    public string? NameKey { get; init; }

    public ThemeBackgroundKind Background { get; init; } = ThemeBackgroundKind.Solid;

    /// <summary>Palette key of a solid background (see <see cref="ThemePalette"/>).</summary>
    public string SolidColor { get; init; } = ThemePalette.BlackKey;

    /// <summary>Key of a gradient background (see <see cref="ThemeGradients"/>).</summary>
    public string? GradientId { get; init; }

    /// <summary>Picture file name inside the themes picture folder.</summary>
    public string? ImageFileName { get; init; }

    /// <summary>Veil over a picture: below 0 darkens, above 0 lightens (-0.85 to 0.85).</summary>
    public double ImageOverlay { get; init; } = -0.45;

    /// <summary>Key of a line-art motif (see <see cref="ThemeMotifs"/>); null = none.</summary>
    public string? MotifId { get; init; }

    public MotifPlacement MotifPlacement { get; init; } = MotifPlacement.Corners;

    public string FontFamily { get; init; } = "Segoe UI";

    /// <summary>Text colour as #RRGGBB, or null for automatic (best contrast with the background).</summary>
    public string? TextColor { get; init; }

    /// <summary>Margin on each side, as a percentage of the screen size (4 to 18).</summary>
    public double MarginPercent { get; init; } = 6;

    [JsonIgnore]
    public bool IsBuiltIn { get; init; }

    [JsonIgnore]
    public bool HasMotif => !string.IsNullOrWhiteSpace(MotifId);
}

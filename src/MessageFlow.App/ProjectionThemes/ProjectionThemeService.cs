using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MessageFlow.App.Localization;
using MessageFlow.Data;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>Whether sermons, Bible and songs use a theme (off by default: black screen, current fonts).</summary>
public sealed record ProjectionThemeSettings
{
    public bool ApplyToLibrary { get; init; }

    public string? LibraryThemeId { get; init; }
}

/// <summary>
/// The built-in themes and the operator's own themes. Operator themes and their pictures live in
/// user-content\themes; the library setting lives in the settings folder. The library database is
/// never touched.
/// </summary>
public sealed class ProjectionThemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static ProjectionThemeService? instance;
    private readonly List<ProjectionTheme> custom = [];
    private ProjectionThemeSettings settings = new();

    public ProjectionThemeService(string rootDirectory, string settingsFile)
    {
        RootDirectory = rootDirectory;
        SettingsFile = settingsFile;
        Load();
    }

    public static ProjectionThemeService Instance => instance ??= new ProjectionThemeService(
        Path.Combine(MessageFlowDatabase.UserContentDirectory, "themes"),
        Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "projection-theme.json"));

    /// <summary>
    /// Replaces the shared service, for verification tools that check the projection with a theme
    /// kept in a temporary folder (so no real setting is written).
    /// </summary>
    public static void UseInstance(ProjectionThemeService service) => instance = service;

    public string RootDirectory { get; }

    public string SettingsFile { get; }

    public string ImageDirectory => Path.Combine(RootDirectory, "pictures");

    private string ThemesFile => Path.Combine(RootDirectory, "themes.json");

    /// <summary>Raised after a theme or the library setting changed.</summary>
    public event Action? Changed;

    public static IReadOnlyList<ProjectionTheme> BuiltIn { get; } = CreateBuiltIns();

    public IReadOnlyList<ProjectionTheme> Custom => custom;

    public IReadOnlyList<ProjectionTheme> All => [.. BuiltIn, .. custom];

    public ProjectionThemeSettings Settings => settings;

    /// <summary>The theme for sermons, Bible and songs, or null when that option is off.</summary>
    public ProjectionTheme? LibraryTheme => settings.ApplyToLibrary ? Find(settings.LibraryThemeId) : null;

    public ProjectionTheme? Find(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : All.FirstOrDefault(theme => theme.Id == id);

    public static string DisplayName(ProjectionTheme theme) =>
        theme.IsBuiltIn && theme.NameKey is not null ? Loc.T(theme.NameKey) : theme.Name;

    public string? ImagePath(ProjectionTheme theme) =>
        theme.Background == ThemeBackgroundKind.Image && !string.IsNullOrWhiteSpace(theme.ImageFileName)
            ? Path.Combine(ImageDirectory, Path.GetFileName(theme.ImageFileName))
            : null;

    public string ImportImage(string sourcePath)
    {
        Directory.CreateDirectory(ImageDirectory);
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(sourcePath).ToLowerInvariant()}";
        File.Copy(sourcePath, Path.Combine(ImageDirectory, name));
        return name;
    }

    public void SaveCustom(ProjectionTheme theme)
    {
        if (theme.IsBuiltIn)
        {
            throw new InvalidOperationException("Built-in themes cannot be changed.");
        }

        var index = custom.FindIndex(existing => existing.Id == theme.Id);
        if (index >= 0)
        {
            custom[index] = theme;
        }
        else
        {
            custom.Add(theme);
        }

        WriteThemes();
        Changed?.Invoke();
    }

    public void DeleteCustom(string id)
    {
        if (custom.RemoveAll(theme => theme.Id == id) == 0)
        {
            return;
        }

        WriteThemes();
        if (settings.LibraryThemeId == id)
        {
            SaveSettings(new ProjectionThemeSettings());
        }

        Changed?.Invoke();
    }

    public void SaveSettings(ProjectionThemeSettings newSettings)
    {
        settings = newSettings;
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings, JsonOptions));
        Changed?.Invoke();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(ThemesFile))
            {
                var loaded = JsonSerializer.Deserialize<List<ProjectionTheme>>(File.ReadAllText(ThemesFile), JsonOptions) ?? [];
                custom.AddRange(loaded.Where(theme => !string.IsNullOrWhiteSpace(theme.Id) && BuiltIn.All(builtIn => builtIn.Id != theme.Id))
                    .Select(theme => theme with { IsBuiltIn = false }));
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Saved projection themes could not be read.", ex);
        }

        try
        {
            if (File.Exists(SettingsFile))
            {
                settings = JsonSerializer.Deserialize<ProjectionThemeSettings>(File.ReadAllText(SettingsFile), JsonOptions) ?? new();
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection theme setting could not be read; sermons, Bible and songs stay on the default screen.", ex);
            settings = new();
        }
    }

    private void WriteThemes()
    {
        Directory.CreateDirectory(RootDirectory);
        var temporary = ThemesFile + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(custom, JsonOptions));
        File.Move(temporary, ThemesFile, overwrite: true);
    }

    private static IReadOnlyList<ProjectionTheme> CreateBuiltIns()
    {
        var themes = new List<ProjectionTheme>();
        foreach (var color in ThemePalette.Colors)
        {
            themes.Add(new ProjectionTheme
            {
                Id = $"solid-{color.Key}",
                NameKey = color.NameKey,
                Background = ThemeBackgroundKind.Solid,
                SolidColor = color.Key,
                IsBuiltIn = true
            });
        }

        foreach (var gradient in ThemeGradients.All)
        {
            themes.Add(new ProjectionTheme
            {
                Id = $"gradient-{gradient.Id}",
                NameKey = gradient.NameKey,
                Background = ThemeBackgroundKind.Gradient,
                GradientId = gradient.Id,
                FontFamily = gradient.Id is "parchment" or "sky" ? "Georgia" : "Segoe UI",
                IsBuiltIn = true
            });
        }

        // Each motif on a background that suits it, with wider margins so the drawing has room.
        (string Motif, ThemeBackgroundKind Kind, string Background, MotifPlacement Placement, string Font)[] motifThemes =
        [
            ("olive", ThemeBackgroundKind.Solid, "cream", MotifPlacement.Corners, "Georgia"),
            ("dove", ThemeBackgroundKind.Solid, "navy", MotifPlacement.Watermark, "Segoe UI"),
            ("wheat", ThemeBackgroundKind.Gradient, "dawn", MotifPlacement.Corners, "Segoe UI"),
            ("cross", ThemeBackgroundKind.Solid, "black", MotifPlacement.Watermark, "Segoe UI"),
            ("book", ThemeBackgroundKind.Gradient, "parchment", MotifPlacement.Watermark, "Georgia"),
            ("rays", ThemeBackgroundKind.Gradient, "evening", MotifPlacement.Corners, "Segoe UI"),
            ("scroll", ThemeBackgroundKind.Solid, "green", MotifPlacement.Corners, "Georgia"),
            ("vine", ThemeBackgroundKind.Solid, "burgundy", MotifPlacement.Corners, "Georgia"),
            ("star", ThemeBackgroundKind.Gradient, "night", MotifPlacement.Corners, "Segoe UI")
        ];

        foreach (var (motif, kind, background, placement, font) in motifThemes)
        {
            themes.Add(new ProjectionTheme
            {
                Id = $"motif-{motif}",
                NameKey = ThemeMotifs.Find(motif)!.NameKey,
                Background = kind,
                SolidColor = kind == ThemeBackgroundKind.Solid ? background : ThemePalette.BlackKey,
                GradientId = kind == ThemeBackgroundKind.Gradient ? background : null,
                MotifId = motif,
                MotifPlacement = placement,
                FontFamily = font,
                MarginPercent = 11,
                IsBuiltIn = true
            });
        }

        return themes;
    }
}

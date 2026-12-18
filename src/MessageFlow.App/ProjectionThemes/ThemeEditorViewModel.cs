using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using MessageFlow.App.FreePages;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using Microsoft.Win32;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>A choice shown with its translated name.</summary>
public sealed record NamedChoice(string? Key, string Name, Brush? Swatch = null)
{
    public override string ToString() => Name;
}

/// <summary>
/// The Backgrounds and themes window: a gallery of every theme with a live preview, and an editor
/// for the operator's own themes. A text colour below WCAG AA cannot be saved.
/// </summary>
public sealed class ThemeEditorViewModel : ObservableObject
{
    private static readonly string[] Fonts =
        ["Segoe UI", "Georgia", "Cambria", "Calibri", "Constantia", "Palatino Linotype", "Bahnschrift", "Arial"];

    private static readonly (string Hex, string NameKey)[] TextColors =
    [
        ("#FFFFFF", "Color_White"),
        ("#14141A", "Color_Black"),
        ("#F4ECD8", "Color_Cream"),
        ("#131F3B", "Color_Navy"),
        ("#1C382C", "Color_DeepGreen"),
        ("#5A1A2A", "Color_Burgundy"),
        ("#EEB486", "Color_SoftOrange"),
        ("#38434F", "Color_Slate")
    ];

    private readonly ProjectionThemeService service;
    private readonly Action<string?>? useForFreePage;
    private ThemeChoice? selectedTheme;
    private string editId = string.Empty;
    private bool editIsBuiltIn;
    private string name = string.Empty;
    private ThemeBackgroundKind backgroundKind;
    private NamedChoice? selectedColor;
    private NamedChoice? selectedGradient;
    private string? imageFileName;
    private double imageOverlay = -0.45;
    private NamedChoice? selectedMotif;
    private MotifPlacement motifPlacement;
    private string fontFamily = "Segoe UI";
    private NamedChoice? selectedTextColor;
    private double marginPercent = 6;
    private string message = string.Empty;
    private bool loading;

    /// <summary>"Automatic" and the text colours, for themes and church songs.</summary>
    public static IReadOnlyList<NamedChoice> CreateTextColorChoices() =>
    [
        new NamedChoice(null, Loc.T("Theme_TextAuto")),
        .. TextColors.Select(color => new NamedChoice(color.Hex, Loc.T(color.NameKey), ThemeColors.TryParse(color.Hex, out var parsed) ? ThemeColors.Frozen(new SolidColorBrush(parsed)) : null))
    ];

    public ThemeEditorViewModel(ProjectionThemeService service, string? selectedId, Action<string?>? useForFreePage)
    {
        this.service = service;
        this.useForFreePage = useForFreePage;
        Colors = ThemePalette.Colors.Select(color => new NamedChoice(color.Key, Loc.T(color.NameKey), color.Brush)).ToList();
        Gradients = ThemeGradients.All.Select(gradient => new NamedChoice(gradient.Id, Loc.T(gradient.NameKey), gradient.CreateBrush())).ToList();
        Motifs = [new NamedChoice(null, Loc.T("Motif_None")), .. ThemeMotifs.All.Select(motif => new NamedChoice(motif.Id, Loc.T(motif.NameKey)))];
        TextColorChoices = CreateTextColorChoices();
        FontChoices = Fonts;

        SaveCommand = new RelayCommand(() => Save(asNew: editIsBuiltIn), () => CanSave);
        SaveAsNewCommand = new RelayCommand(() => Save(asNew: true), () => CanSave);
        DeleteCommand = new RelayCommand(Delete, () => !editIsBuiltIn && service.Find(editId) is not null);
        ChoosePictureCommand = new RelayCommand(ChoosePicture);
        UseForFreePageCommand = new RelayCommand(() => useForFreePage?.Invoke(SelectedTheme?.Id), () => useForFreePage is not null && SelectedTheme is not null);
        UseForLibraryCommand = new RelayCommand(() => UseForLibrary(SelectedTheme?.Id), () => SelectedTheme is not null);

        ReloadThemes(selectedId);
    }

    public ObservableCollection<ThemeChoice> Themes { get; } = [];

    public IReadOnlyList<NamedChoice> Colors { get; }

    public IReadOnlyList<NamedChoice> Gradients { get; }

    public IReadOnlyList<NamedChoice> Motifs { get; }

    public IReadOnlyList<NamedChoice> TextColorChoices { get; }

    public IReadOnlyList<string> FontChoices { get; }

    public RelayCommand SaveCommand { get; }

    public RelayCommand SaveAsNewCommand { get; }

    public RelayCommand DeleteCommand { get; }

    public RelayCommand ChoosePictureCommand { get; }

    public RelayCommand UseForFreePageCommand { get; }

    /// <summary>Only when the window was opened from the free page; elsewhere the button was always grey.</summary>
    public bool CanUseForFreePage => useForFreePage is not null;

    /// <summary>1.0.13: the selected theme becomes the theme of sermons, Bible and songs, remembered.</summary>
    public RelayCommand UseForLibraryCommand { get; }

    /// <summary>Raised when the theme being edited changes, so the preview redraws.</summary>
    public event Action? PreviewChanged;

    public ThemeChoice? SelectedTheme
    {
        get => selectedTheme;
        set
        {
            if (SetProperty(ref selectedTheme, value) && value is not null)
            {
                LoadIntoEditor(value.Theme);
            }

            UseForFreePageCommand.RaiseCanExecuteChanged();
            UseForLibraryCommand.RaiseCanExecuteChanged();
        }
    }

    public string Name
    {
        get => name;
        set
        {
            if (SetProperty(ref name, value ?? string.Empty))
            {
                RaiseEdited();
            }
        }
    }

    public bool IsBuiltInSelected => editIsBuiltIn;

    public bool IsColourBackground
    {
        get => backgroundKind == ThemeBackgroundKind.Solid;
        set => SetBackgroundKind(value, ThemeBackgroundKind.Solid);
    }

    public bool IsGradientBackground
    {
        get => backgroundKind == ThemeBackgroundKind.Gradient;
        set => SetBackgroundKind(value, ThemeBackgroundKind.Gradient);
    }

    public bool IsPictureBackground
    {
        get => backgroundKind == ThemeBackgroundKind.Image;
        set => SetBackgroundKind(value, ThemeBackgroundKind.Image);
    }

    public NamedChoice? SelectedColor
    {
        get => selectedColor;
        set
        {
            if (SetProperty(ref selectedColor, value))
            {
                RaiseEdited();
            }
        }
    }

    public NamedChoice? SelectedGradient
    {
        get => selectedGradient;
        set
        {
            if (SetProperty(ref selectedGradient, value))
            {
                RaiseEdited();
            }
        }
    }

    public string PictureName => imageFileName is null ? Loc.T("Theme_NoPicture") : Path.GetFileName(imageFileName);

    /// <summary>-0.85 (darker) to 0.85 (lighter).</summary>
    public double ImageOverlay
    {
        get => imageOverlay;
        set
        {
            if (SetProperty(ref imageOverlay, Math.Clamp(value, -0.85, 0.85)))
            {
                RaiseEdited();
            }
        }
    }

    public NamedChoice? SelectedMotif
    {
        get => selectedMotif;
        set
        {
            if (SetProperty(ref selectedMotif, value))
            {
                OnPropertyChanged(nameof(HasMotif));
                RaiseEdited();
            }
        }
    }

    public bool HasMotif => selectedMotif?.Key is not null;

    public bool IsMotifCorners
    {
        get => motifPlacement == MotifPlacement.Corners;
        set => SetPlacement(value, MotifPlacement.Corners);
    }

    public bool IsMotifWatermark
    {
        get => motifPlacement == MotifPlacement.Watermark;
        set => SetPlacement(value, MotifPlacement.Watermark);
    }

    public string FontFamily
    {
        get => fontFamily;
        set
        {
            if (SetProperty(ref fontFamily, string.IsNullOrWhiteSpace(value) ? "Segoe UI" : value))
            {
                RaiseEdited();
            }
        }
    }

    public NamedChoice? SelectedTextColor
    {
        get => selectedTextColor;
        set
        {
            if (SetProperty(ref selectedTextColor, value))
            {
                RaiseEdited();
            }
        }
    }

    public double MarginPercent
    {
        get => marginPercent;
        set
        {
            if (SetProperty(ref marginPercent, Math.Clamp(Math.Round(value), 4, 18)))
            {
                RaiseEdited();
            }
        }
    }

    /// <summary>The theme as currently edited (what the preview shows).</summary>
    public ProjectionTheme EditedTheme => new()
    {
        Id = string.IsNullOrEmpty(editId) ? Guid.NewGuid().ToString("N") : editId,
        Name = string.IsNullOrWhiteSpace(Name) ? Loc.T("Theme_NewName") : Name.Trim(),
        Background = backgroundKind,
        SolidColor = SelectedColor?.Key ?? ThemePalette.BlackKey,
        GradientId = SelectedGradient?.Key ?? ThemeGradients.All[0].Id,
        ImageFileName = imageFileName,
        ImageOverlay = ImageOverlay,
        MotifId = SelectedMotif?.Key,
        MotifPlacement = motifPlacement,
        FontFamily = FontFamily,
        TextColor = SelectedTextColor?.Key,
        MarginPercent = MarginPercent
    };

    /// <summary>Contrast of the chosen text colour, before any automatic fallback.</summary>
    public double EditedContrast { get; private set; } = 21;

    public bool MeetsContrast => EditedContrast >= ThemeColors.MinimumContrast;

    public string ContrastText => Loc.F(MeetsContrast ? "Theme_Contrast" : "Theme_ContrastLow", EditedContrast.ToString("0.0", CultureInfo.CurrentCulture));

    public bool CanSave => MeetsContrast && (backgroundKind != ThemeBackgroundKind.Image || imageFileName is not null);

    public string Message
    {
        get => message;
        private set => SetProperty(ref message, value ?? string.Empty);
    }

    // ---- Library option (off by default) ----

    public bool ApplyToLibrary
    {
        get => service.Settings.ApplyToLibrary;
        set
        {
            var themeId = value ? SelectedTheme?.Id ?? service.Settings.LibraryThemeId : service.Settings.LibraryThemeId;
            if (value && themeId is null)
            {
                return;
            }

            service.SaveSettings(new ProjectionThemeSettings { ApplyToLibrary = value, LibraryThemeId = themeId });
            OnPropertyChanged(nameof(ApplyToLibrary));
            OnPropertyChanged(nameof(LibraryThemeText));
            App.LogStartupMessage($"Theme for sermons, Bible and songs: {(value ? themeId : "off (default)")}.");
        }
    }

    private void UseForLibrary(string? themeId)
    {
        if (themeId is null || service.Find(themeId) is not { } theme)
        {
            return;
        }

        service.SaveSettings(new ProjectionThemeSettings { ApplyToLibrary = true, LibraryThemeId = themeId });
        OnPropertyChanged(nameof(ApplyToLibrary));
        OnPropertyChanged(nameof(LibraryThemeText));
        Message = Loc.F("Theme_UsedForLibrary", ProjectionThemeService.DisplayName(theme));
        App.LogStartupMessage($"Theme for sermons, Bible and songs: {themeId}.");
    }

    public string LibraryThemeText => Loc.F(
        "Theme_LibraryCurrent",
        service.LibraryTheme is { } theme ? ProjectionThemeService.DisplayName(theme) : Loc.T("Theme_Default"));

    // ---- Internals ----

    private void ReloadThemes(string? selectId)
    {
        Themes.Clear();
        foreach (var theme in service.All)
        {
            Themes.Add(new ThemeChoice(theme.Id, ProjectionThemeService.DisplayName(theme), theme));
        }

        SelectedTheme = Themes.FirstOrDefault(choice => choice.Id == selectId) ?? Themes.FirstOrDefault();
    }

    private void LoadIntoEditor(ProjectionTheme? theme)
    {
        theme ??= ProjectionThemeService.BuiltIn[0];
        loading = true;
        editId = theme.Id;
        editIsBuiltIn = theme.IsBuiltIn;
        Name = theme.IsBuiltIn ? Loc.F("Theme_CopyName", ProjectionThemeService.DisplayName(theme)) : theme.Name;
        backgroundKind = theme.Background;
        SelectedColor = Colors.FirstOrDefault(color => color.Key == theme.SolidColor) ?? Colors[0];
        SelectedGradient = Gradients.FirstOrDefault(gradient => gradient.Key == theme.GradientId) ?? Gradients[0];
        imageFileName = theme.ImageFileName;
        ImageOverlay = theme.ImageOverlay;
        SelectedMotif = Motifs.FirstOrDefault(motif => motif.Key == theme.MotifId) ?? Motifs[0];
        motifPlacement = theme.MotifPlacement;
        FontFamily = theme.FontFamily;
        SelectedTextColor = TextColorChoices.FirstOrDefault(color => string.Equals(color.Key, theme.TextColor, StringComparison.OrdinalIgnoreCase)) ?? TextColorChoices[0];
        MarginPercent = theme.MarginPercent;
        Message = theme.IsBuiltIn ? Loc.T("Theme_BuiltInHint") : string.Empty;
        loading = false;
        foreach (var property in new[]
                 {
                     nameof(IsColourBackground), nameof(IsGradientBackground), nameof(IsPictureBackground), nameof(PictureName),
                     nameof(IsMotifCorners), nameof(IsMotifWatermark), nameof(IsBuiltInSelected)
                 })
        {
            OnPropertyChanged(property);
        }

        DeleteCommand.RaiseCanExecuteChanged();
        RaiseEdited();
    }

    private void SetBackgroundKind(bool isChecked, ThemeBackgroundKind kind)
    {
        if (!isChecked || backgroundKind == kind)
        {
            return;
        }

        backgroundKind = kind;
        OnPropertyChanged(nameof(IsColourBackground));
        OnPropertyChanged(nameof(IsGradientBackground));
        OnPropertyChanged(nameof(IsPictureBackground));
        RaiseEdited();
    }

    private void SetPlacement(bool isChecked, MotifPlacement placement)
    {
        if (!isChecked || motifPlacement == placement)
        {
            return;
        }

        motifPlacement = placement;
        OnPropertyChanged(nameof(IsMotifCorners));
        OnPropertyChanged(nameof(IsMotifWatermark));
        RaiseEdited();
    }

    private void RaiseEdited()
    {
        if (loading)
        {
            return;
        }

        var edited = EditedTheme;
        var look = ThemeLook.Resolve(edited with { TextColor = null }, service);
        EditedContrast = ThemeColors.TryParse(edited.TextColor, out var chosen)
            ? ThemeColors.WorstContrast(chosen, look.Samples)
            : look.WorstContrast;
        OnPropertyChanged(nameof(EditedContrast));
        OnPropertyChanged(nameof(MeetsContrast));
        OnPropertyChanged(nameof(ContrastText));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.RaiseCanExecuteChanged();
        SaveAsNewCommand.RaiseCanExecuteChanged();
        PreviewChanged?.Invoke();
    }

    private void ChoosePicture()
    {
        var images = string.Join(';', FreePageStore.ImageExtensions.Select(ext => "*" + ext));
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Theme_ChoosePicture"),
            Filter = $"{Loc.T("Theme_KindPicture")}|{images}",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (FreePageStage.LoadImage(dialog.FileName) is null)
        {
            Message = Loc.T("FreePage_Unsupported");
            return;
        }

        try
        {
            imageFileName = service.ImportImage(dialog.FileName);
            backgroundKind = ThemeBackgroundKind.Image;
            OnPropertyChanged(nameof(IsColourBackground));
            OnPropertyChanged(nameof(IsGradientBackground));
            OnPropertyChanged(nameof(IsPictureBackground));
            OnPropertyChanged(nameof(PictureName));
            Message = string.Empty;
            RaiseEdited();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Theme picture could not be copied.", ex);
            Message = Loc.F("FreePage_SaveFailed", ex.Message);
        }
    }

    private void Save(bool asNew)
    {
        if (!CanSave)
        {
            return;
        }

        try
        {
            var theme = EditedTheme with { IsBuiltIn = false, NameKey = null };
            if (asNew || editIsBuiltIn || service.Find(theme.Id) is null)
            {
                theme = theme with { Id = Guid.NewGuid().ToString("N") };
            }

            service.SaveCustom(theme);
            Message = Loc.F("Theme_Saved", theme.Name);
            ReloadThemes(theme.Id);

            // 1.0.13: with "also for sermons, Bible and songs" on, the theme just saved is the one
            // they show (before, they kept the theme that was selected when the box was ticked).
            if (service.Settings.ApplyToLibrary)
            {
                UseForLibrary(theme.Id);
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Theme could not be saved.", ex);
            Message = Loc.F("FreePage_SaveFailed", ex.Message);
        }
    }

    private void Delete()
    {
        var theme = service.Find(editId);
        if (theme is null || theme.IsBuiltIn)
        {
            return;
        }

        var answer = MessageBox.Show(
            Loc.F("Theme_DeleteConfirm", theme.Name),
            Loc.T("ThemeEditor_Title"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        service.DeleteCustom(theme.Id);
        OnPropertyChanged(nameof(ApplyToLibrary));
        OnPropertyChanged(nameof(LibraryThemeText));
        ReloadThemes(null);
    }
}

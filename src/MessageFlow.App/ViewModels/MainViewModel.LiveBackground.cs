using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.Core.Localization;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// 1.0.12, operator feedback "I don't know how to make the projection background white": one
/// click in the Live panel sets the background of sermons, Bible and songs to black or white.
/// The choice is the same setting as "Backgrounds and themes…" (projection-theme.json in the
/// settings folder), so it is remembered between sessions. Only the background and text colour
/// change; the text size and fit stay exactly the same.
/// </summary>
public sealed partial class MainViewModel
{
    public const string WhiteThemeId = "solid-white";

    private RelayCommand? setLiveBackgroundBlackCommand;
    private RelayCommand? setLiveBackgroundWhiteCommand;
    private bool liveBackgroundSubscribed;

    public RelayCommand SetLiveBackgroundBlackCommand => setLiveBackgroundBlackCommand ??= new RelayCommand(() => SetLiveBackground(null));

    public RelayCommand SetLiveBackgroundWhiteCommand => setLiveBackgroundWhiteCommand ??= new RelayCommand(() => SetLiveBackground(WhiteThemeId));

    public bool IsLiveBackgroundBlack
    {
        get
        {
            SubscribeLiveBackground();
            return ProjectionThemeService.Instance.LibraryTheme is null;
        }
    }

    public bool IsLiveBackgroundWhite
    {
        get
        {
            SubscribeLiveBackground();
            return ProjectionThemeService.Instance.LibraryTheme?.Id == WhiteThemeId;
        }
    }

    /// <summary>True when another theme (not plain black or white) is in use.</summary>
    public bool IsLiveBackgroundTheme => !IsLiveBackgroundBlack && !IsLiveBackgroundWhite;

    public string LiveBackgroundText
    {
        get
        {
            var theme = ProjectionThemeService.Instance.LibraryTheme;
            return Loc.F("Live_BackgroundNow", theme is null ? Loc.T("Live_BgBlack") : ProjectionThemeService.DisplayName(theme));
        }
    }

    /// <summary>Null = black (no theme), otherwise the theme for sermons, Bible and songs.</summary>
    public void SetLiveBackground(string? themeId)
    {
        var service = ProjectionThemeService.Instance;
        service.SaveSettings(themeId is null
            ? new ProjectionThemeSettings { ApplyToLibrary = false, LibraryThemeId = service.Settings.LibraryThemeId }
            : new ProjectionThemeSettings { ApplyToLibrary = true, LibraryThemeId = themeId });
        StatusText = LiveBackgroundText;
    }

    private void SubscribeLiveBackground()
    {
        if (liveBackgroundSubscribed)
        {
            return;
        }

        liveBackgroundSubscribed = true;
        ProjectionThemeService.Instance.Changed += RaiseLiveBackground;
        Localizer.Instance.LanguageChanged += (_, _) => RaiseLiveBackground();
    }

    /// <summary>The theme editor closed without a choice: the chip of the background really in use lights up again.</summary>
    public void RefreshLiveBackgroundChips() => RaiseLiveBackground();

    private void RaiseLiveBackground()
    {
        OnPropertyChanged(nameof(IsLiveBackgroundBlack));
        OnPropertyChanged(nameof(IsLiveBackgroundWhite));
        OnPropertyChanged(nameof(IsLiveBackgroundTheme));
        OnPropertyChanged(nameof(LiveBackgroundText));
    }
}

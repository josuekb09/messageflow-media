using System.Windows;
using MessageFlow.App.FreePages;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;

namespace MessageFlow.App;

public partial class ThemeEditorWindow : Window
{
    private readonly ThemeEditorViewModel viewModel;

    public ThemeEditorWindow(string? selectedThemeId, Action<string?>? useForFreePage, string useLabelKey = "Theme_UseForFreePage")
    {
        InitializeComponent();
        WindowPlacement.ConfigureDialog(this, 1280, 820, 1000, 620, canResize: true);
        viewModel = new ThemeEditorViewModel(ProjectionThemeService.Instance, selectedThemeId, useForFreePage);
        viewModel.PreviewChanged += UpdatePreview;
        DataContext = viewModel;
        UseThemeButton.Content = Loc.T(useLabelKey);
        Loaded += (_, _) => UpdatePreview();
    }

    /// <summary>The preview is the projector's free-page stage showing a real verse on the edited theme.</summary>
    private void UpdatePreview()
    {
        PreviewStage.Look = ThemeLook.Resolve(viewModel.EditedTheme);
        PreviewStage.Show(new FreePage { Text = Loc.T("Theme_SampleText"), Reference = Loc.T("Theme_SampleReference"), ThemeId = viewModel.EditedTheme.Id });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

using System.Windows;
using MessageFlow.App.ViewModels;

namespace MessageFlow.App;

/// <summary>
/// 1.0.13 phase 5: the operator's settings (language, projector screen, logo, default size, theme)
/// and the way into the administration, which asks for the PIN.
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>Set when the operator asked for the administration and gave the right PIN.</summary>
    public bool AdministrationRequested { get; private set; }

    private void OpenThemes_Click(object sender, RoutedEventArgs e)
    {
        var window = new ThemeEditorWindow(null, null)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void Administration_Click(object sender, RoutedEventArgs e)
    {
        if (AdminPinWindow.Unlock(this))
        {
            AdministrationRequested = true;
            Close();
        }
    }

    private void Help_Click(object sender, RoutedEventArgs e) => KeyboardHelpWindow.ShowFor(this);

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

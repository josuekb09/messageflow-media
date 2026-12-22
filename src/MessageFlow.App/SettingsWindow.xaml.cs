using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using MessageFlow.App.Localization;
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
        AboutVersionText.Text = Loc.F("About_Version", LicenseWindow.AppVersion());
        DataContext = viewModel;
        MaxHeight = SystemParameters.WorkArea.Height;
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

    /// <summary>1.0.14: opens the publisher's page in the web browser. The address is the button's own Tag.</summary>
    private void OpenSource_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string address })
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = address, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            App.LogStartupError("Open source link failed.", ex);
            MessageBox.Show(this, Loc.F("Msg_SourceLinkFailed", address), Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Help_Click(object sender, RoutedEventArgs e) => KeyboardHelpWindow.ShowFor(this);

    /// <summary>1.0.14: LICENSE, NOTICE.md and the third-party licenses, from the program itself.</summary>
    private void License_Click(object sender, RoutedEventArgs e) => LicenseWindow.ShowFor(this);

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

using System.IO;
using System.Reflection;
using System.Windows;

namespace MessageFlow.App;

/// <summary>
/// 1.0.14: LICENSE, NOTICE.md and the third-party license summary, read from the program itself.
/// The texts are shown as written, never translated: the English license is the one that applies.
/// </summary>
public partial class LicenseWindow : Window
{
    /// <summary>The documents, in the order they are shown, by their resource names.</summary>
    public static readonly IReadOnlyList<string> Documents =
        ["MessageFlow.LICENSE", "MessageFlow.NOTICE.md", "MessageFlow.ThirdPartyLicenses.txt"];

    public LicenseWindow()
    {
        InitializeComponent();
        WindowPlacement.ConfigureDialog(this, 820, 720, 560, 420, canResize: true);
        LicenseText.Text = AllText();
    }

    public static string AllText() =>
        string.Join(Environment.NewLine + Environment.NewLine + new string('-', 60) + Environment.NewLine + Environment.NewLine,
            Documents.Select(Read));

    public static string Read(string resource)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is not built into MessageFlow.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }

    /// <summary>"1.0.14" from the program's own version.</summary>
    public static string AppVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
        return version.ToString(3);
    }

    public static void ShowFor(Window owner)
    {
        if (Application.Current.Windows.OfType<LicenseWindow>().FirstOrDefault() is { } open)
        {
            open.Activate();
            return;
        }

        new LicenseWindow { Owner = owner }.ShowDialog();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

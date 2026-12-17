using System.Windows;
using MessageFlow.App.Localization;

namespace MessageFlow.App;

/// <summary>
/// 1.0.13 F6: the keys of MessageFlow, written from the key handlers of the main window, the
/// projection window and the song editor. A key added there is added here.
/// </summary>
public partial class KeyboardHelpWindow : Window
{
    public sealed record Row(string Keys, string What);

    public sealed record Section(string Title, IReadOnlyList<Row> Rows);

    public KeyboardHelpWindow()
    {
        InitializeComponent();
        WindowPlacement.ConfigureDialog(this, 820, 720, 560, 420, canResize: true);
        Sections.ItemsSource = Build();
    }

    public static IReadOnlyList<Section> Build()
    {
        var enter = Loc.T("Help_EnterKey");
        var esc = Loc.T("Help_EscKey");
        return
        [
            new(Loc.T("Help_General"),
            [
                new("F1", Loc.T("Help_F1")),
                new("Ctrl+1 … Ctrl+6", Loc.T("Help_Tabs")),
                new("Ctrl+F", Loc.T("Help_CtrlF")),
                new(esc, Loc.T("Help_Esc")),
                new("Ctrl+Shift+A", Loc.T("Help_Admin")),
            ]),
            new(Loc.T("Help_Projecting"),
            [
                new(enter, Loc.T("Help_Enter")),
                new(Loc.T("Help_NextKeys"), Loc.T("Help_Next")),
                new(Loc.T("Help_PreviousKeys"), Loc.T("Help_Previous")),
                new("B", Loc.T("Help_B")),
                new("L", Loc.T("Help_L")),
                new("Ctrl +   Ctrl −   Ctrl+0", Loc.T("Help_TextSize")),
            ]),
            new(Loc.T("Help_Searching"),
            [
                new(enter, Loc.T("Help_BibleEnter")),
                new("↓  ↑", Loc.T("Help_BibleArrows")),
                new(Loc.T("Help_SermonFindKeys"), Loc.T("Help_SermonFind")),
                new(Loc.T("Help_ChapterFindKeys"), Loc.T("Help_ChapterFind")),
            ]),
            new(Loc.T("Help_Other"),
            [
                new("Ctrl+V", Loc.T("Help_Paste")),
                new(Loc.T("Help_ProjectorKeys"), Loc.T("Help_Projector")),
                new("Ctrl+S", Loc.T("Help_EditorSave")),
            ]),
        ];
    }

    /// <summary>One at a time, in front of the window that asked.</summary>
    public static void ShowFor(Window owner)
    {
        if (Application.Current.Windows.OfType<KeyboardHelpWindow>().FirstOrDefault() is { } open)
        {
            open.Activate();
            return;
        }

        new KeyboardHelpWindow { Owner = owner }.ShowDialog();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

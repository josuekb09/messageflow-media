using System.Windows;
using MessageFlow.App.Localization;
using MessageFlow.App.Services;

namespace MessageFlow.App;

/// <summary>
/// 1.0.13 phase 5: asks for the administration PIN, or lets Josué choose it (first time) or change
/// it. <see cref="DialogResult"/> is true when the PIN was right or a new one was saved.
/// </summary>
public partial class AdminPinWindow : Window
{
    private readonly bool choosing;

    private AdminPinWindow(bool choosing)
    {
        this.choosing = choosing;
        InitializeComponent();
        if (choosing)
        {
            HeadingText.Text = AdminPin.IsSet ? Loc.T("Pin_ChangeHeading") : Loc.T("Pin_ChooseHeading");
            DetailText.Text = Loc.F("Pin_ChooseDetail", AdminPin.MinimumLength, AdminPin.MaximumLength);
        }
        else
        {
            HeadingText.Text = Loc.T("Pin_EnterHeading");
            DetailText.Text = Loc.T("Pin_EnterDetail");
            ConfirmPanel.Visibility = Visibility.Collapsed;
        }

        Loaded += (_, _) => PinBox.Focus();
    }

    /// <summary>
    /// When set, answers in place of the window (argument: true when a PIN is to be chosen), so
    /// tests never wait on a dialog that needs a person.
    /// </summary>
    public static Func<bool, bool>? Answer { get; set; }

    /// <summary>True when the operator may open the administration: the right PIN, or a first PIN just chosen.</summary>
    public static bool Unlock(Window owner)
    {
        if (Answer is { } answer)
        {
            return answer(!AdminPin.IsSet);
        }

        var dialog = new AdminPinWindow(choosing: !AdminPin.IsSet) { Owner = owner };
        return dialog.ShowDialog() == true;
    }

    /// <summary>Lets the administrator choose a new PIN.</summary>
    public static bool Change(Window owner)
    {
        if (Answer is { } answer)
        {
            return answer(true);
        }

        var dialog = new AdminPinWindow(choosing: true) { Owner = owner };
        return dialog.ShowDialog() == true;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var pin = PinBox.Password;
        if (!choosing)
        {
            if (AdminPin.Verify(pin))
            {
                DialogResult = true;
                return;
            }

            ShowError(Loc.T("Pin_Wrong"));
            PinBox.Clear();
            PinBox.Focus();
            return;
        }

        if (!AdminPin.IsValidFormat(pin))
        {
            ShowError(Loc.F("Pin_Format", AdminPin.MinimumLength, AdminPin.MaximumLength));
            return;
        }

        if (pin != ConfirmBox.Password)
        {
            ShowError(Loc.T("Pin_Mismatch"));
            ConfirmBox.Clear();
            ConfirmBox.Focus();
            return;
        }

        if (!AdminPin.Set(pin))
        {
            ShowError(Loc.T("Pin_SaveFailed"));
            return;
        }

        App.LogStartupMessage("Administration PIN chosen.");
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}

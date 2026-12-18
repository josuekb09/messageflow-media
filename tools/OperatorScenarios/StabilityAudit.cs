using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;

namespace OperatorScenarios;

/// <summary>1.0.13 F6: keyboard help, the copies of the church's work, and the reopening after a crash.</summary>
internal sealed partial class Runner
{
    private void AuditStability(LanguageCase language)
    {
        auditWindow = "Keyboard help";
        AutomationElement HelpClose(AutomationElement help) =>
            help.FindFirstDescendant(cf => cf.ByAutomationId("HelpCloseButton")) ?? throw new StepFailure("no Close button");

        Audit("F1 (main window)", "opens the keyboard help in the menu language", () =>
        {
            Foreground();
            Keyboard.Type(VirtualKeyShort.F1);
            var help = Dialog("Help_Title");
            var text = ItemText(help);
            Need(text.Contains(T("Help_Tabs"), StringComparison.Ordinal) && text.Contains(T("Help_B"), StringComparison.Ordinal), "the rows are not in the menu language");
            Screenshot($"f6-{auditLanguage}-help");
            PressIn(help, HelpClose(help));
            WaitClosed("Help_Title");
            return Shorten(T("Help_Tabs"));
        });

        auditWindow = "Settings";
        Audit("Keyboard shortcuts (F1)", "opens the keyboard help", () =>
        {
            Press(Find("SettingsButton"));
            var settings = Dialog("Settings_Title");
            PressIn(settings, settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsHelpButton")) ?? throw new StepFailure("no button"));
            var help = Dialog("Help_Title");
            PressIn(help, HelpClose(help));
            WaitClosed("Help_Title");
            PressIn(settings, settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsCloseButton")));
            WaitClosed("Settings_Title");
            return "opened and closed";
        });

        auditWindow = "Administration, copies";
        var copies = Path.Combine(AppDirectory, "audit-songs", "backups");
        Wait(() => Directory.Exists(copies) && Directory.GetFiles(copies, "messageflow-*.zip").Length > 0, "no weekly copy was made at startup", 20);
        // The administration group changed the PIN: start again from a first PIN.
        File.Delete(Path.Combine(AppDirectory, "settings", "admin-pin.txt"));
        Foreground();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_A);
        AutomationElement? pin = null;
        Wait(() => (pin = AppWindows().Select(w => w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinBox"))).FirstOrDefault(found => found is { IsOffscreen: false })) is not null, "no PIN window");
        pin!.Focus();
        Keyboard.Type(Pin);
        if (AppWindows().Select(w => w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinConfirmBox"))).FirstOrDefault(found => found is { IsOffscreen: false }) is { } confirm)
        {
            confirm.Focus();
            Keyboard.Type(Pin);
        }

        Keyboard.Type(VirtualKeyShort.RETURN);
        var admin = AdminWindow();
        Screenshot($"f6-{auditLanguage}-admin");
        Audit("Put a copy back…", "adds back what is missing, says how much", () =>
        {
            var zip = Directory.GetFiles(copies, "messageflow-*.zip").Max()!;
            PressIn(admin, admin.FindFirstDescendant(cf => cf.ByAutomationId("AdminRestoreCopyButton")) ?? throw new StepFailure("no button"));
            ChooseFile(zip);
            Answer("Backup_Section", yes: true);
            var said = CloseBox(10);
            Need(said.Contains(T("Backup_Restored")[..12], StringComparison.Ordinal), $"no result: {said}");
            return said;
        });
        Audit("Open the folder of the copies", "Explorer shows the copies", () =>
        {
            var desktop = automation.GetDesktop();
            AutomationElement[] Shown() => desktop.FindAllChildren().Where(w => (w.Properties.Name.ValueOrDefault ?? "").StartsWith("backups", StringComparison.Ordinal)).ToArray();
            var before = Shown().Length;
            PressIn(admin, admin.FindFirstDescendant(cf => cf.ByAutomationId("AdminCopiesFolderButton")) ?? throw new StepFailure("no button"));
            Wait(() => Shown().Length > before, "no Explorer window named 'backups'", 10);
            // Only the window this button opened is closed.
            Shown().Last().AsWindow().Close();
            return "Explorer opened on 'backups' and closed";
        });
        PressIn(admin, Ctl(admin, "Admin_CloseTooltip"));
        WaitClosed("Admin_Title");

        auditWindow = "Crash recovery";
        Audit("Start after a crash", "back on the same tab and item, nothing projected", () =>
        {
            SelectTab("2");
            TypeBible(Acceptance[auditLanguage].BiblePhrases[0]);
            Keyboard.Type(VirtualKeyShort.RETURN);
            Thread.Sleep(3500); // noted every 2 s
            var before = TryFind("StatusBarText")?.Name ?? "";
            Process.GetProcessById(app!.ProcessId).Kill();
            app.Dispose();
            app = null;
            Thread.Sleep(1500);
            Launch(language, 0);
            string status = "";
            Wait(() => (status = TryFind("StatusBarText")?.Name ?? "").StartsWith(T("Recovery_ReopenedTab")[..25], StringComparison.Ordinal), $"status after the start: '{status}'", 20);
            Screenshot($"f6-{auditLanguage}-recovered");
            Need(IsChecked("BibleTab"), "not on the Bible tab");
            return $"{Shorten(status)} (before: {Shorten(before)})";
        });
    }
}

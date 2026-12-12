using System.IO;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.12 night check (French runs 18-19 and the acceptance pass): after Ctrl+6, or Esc out of a
/// text box, no control had the keyboard, WPF gave the keys to nobody, and Ctrl+1..6, B, L and
/// the arrows did nothing until the operator clicked. The operator window now puts the keyboard
/// back in its content whenever it is active with no focused control. Checked on the real window
/// by E:\Cache\mf\repro-tab.ps1 (Ctrl+6 then Ctrl+1 from every free page control).
/// </summary>
public sealed class KeyboardStaysInWindowTests
{
    private static string MainWindowCode() =>
        File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\MainWindow.xaml.cs")).Replace("\r\n", "\n");

    [Fact]
    public void Lost_focus_and_activation_both_give_the_keyboard_back()
    {
        var code = MainWindowCode();
        Assert.Contains("AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(MainWindow_LostKeyboardFocus), handledEventsToo: true);", code);
        Assert.Contains("Activated += (_, _) => KeepKeyboardInWindow();", code);
        Assert.Contains("if (e.NewFocus is null)", code);
    }

    [Fact]
    public void Keyboard_goes_back_only_when_the_window_is_active_and_nothing_has_it()
    {
        var code = MainWindowCode();
        var start = code.IndexOf("internal void KeepKeyboardInWindow()", StringComparison.Ordinal);
        Assert.True(start > 0);
        var body = code.Substring(start, code.IndexOf("\n    }\n", start, StringComparison.Ordinal) - start);
        Assert.Contains("IsActive", body);
        Assert.Contains("Keyboard.FocusedElement is null", body);
        Assert.Contains("ReturnFocusToContent();", body);
    }

    [Fact]
    public void Every_clear_focus_is_followed_by_the_guard()
    {
        // Keyboard.ClearFocus() is still used to leave a text box; the guard above then moves the
        // keyboard to the content. A ClearFocus in another window would not be covered.
        foreach (var file in Directory.GetFiles(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(@"\obj\", StringComparison.Ordinal) || file.Contains(@"\bin\", StringComparison.Ordinal))
            {
                continue;
            }

            if (File.ReadAllText(file).Contains("Keyboard.ClearFocus()", StringComparison.Ordinal))
            {
                Assert.True(Path.GetFileName(file).StartsWith("MainWindow", StringComparison.Ordinal), file);
            }
        }
    }
}

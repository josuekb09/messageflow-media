using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core.WindowsAPI;
using RealKeyboard = FlaUI.Core.Input.Keyboard;
using RealMouse = FlaUI.Core.Input.Mouse;

namespace OperatorScenarios;

/// <summary>
/// Every key and every click of this tool goes through here: it only reaches MessageFlow. On
/// 17 December 2026 a WhatsApp notification slid over the window and a click landed in its reply
/// box; with these two classes (they hide FlaUI's own) the tool waits for it to go, or stops.
/// </summary>
internal static class InputGuard
{
    public static int ProcessId { get; set; }

    public static void UseRealPixels() => SetProcessDpiAwarenessContext(-4);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(nint context);

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(45);

    public static void NeedKeyboard()
    {
        if (!WaitUntilOurs(() => Owner(NativeMethods.GetForegroundWindow())))
        {
            throw new StepFailure("nothing typed: another program has the keyboard");
        }
    }

    public static void NeedPoint(Point point)
    {
        if (!WaitUntilOurs(() => Owner(WindowFromPoint(point))))
        {
            throw new StepFailure("not clicked: another window covers the button");
        }
    }

    private static bool WaitUntilOurs(Func<int> owner)
    {
        var end = DateTime.UtcNow + Patience;
        while (ProcessId == 0 || owner() != ProcessId)
        {
            if (DateTime.UtcNow > end)
            {
                return false;
            }

            Thread.Sleep(100);
        }

        return true;
    }

    private static int Owner(IntPtr handle)
    {
        GetWindowThreadProcessId(handle, out var process);
        return (int)process;
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);
}

internal static class Keyboard
{
    public static void Type(string text)
    {
        foreach (var character in text)
        {
            InputGuard.NeedKeyboard();
            RealKeyboard.Type(character.ToString());
        }
    }

    public static void Type(VirtualKeyShort key)
    {
        InputGuard.NeedKeyboard();
        RealKeyboard.Type(key);
    }

    public static void TypeSimultaneously(params VirtualKeyShort[] keys)
    {
        InputGuard.NeedKeyboard();
        RealKeyboard.TypeSimultaneously(keys);
    }

    /// <summary>A lone Alt, so that Windows lets MessageFlow come back to the front. Types nothing.</summary>
    public static void TapAlt()
    {
        RealKeyboard.Press(VirtualKeyShort.ALT);
        RealKeyboard.Release(VirtualKeyShort.ALT);
    }
}

internal static class Mouse
{
    public static void Click(Point point)
    {
        InputGuard.NeedPoint(point);
        RealMouse.Position = point;
        Thread.Sleep(60);
        InputGuard.NeedPoint(point);
        RealMouse.Click(point);
    }
}

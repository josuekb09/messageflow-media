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
            StopRun();
        }
    }

    public static void NeedPoint(Point point)
    {
        if (!WaitUntilOurs(() => Owner(WindowFromPoint(point))))
        {
            throw new StepFailure("not clicked: another window covers the button");
        }
    }

    /// <summary>Another program kept the front: end the whole run, with nothing typed, and say which one.</summary>
    private static void StopRun()
    {
        var front = "unknown";
        try
        {
            front = System.Diagnostics.Process.GetProcessById(Owner(NativeMethods.GetForegroundWindow())).ProcessName;
        }
        catch (ArgumentException)
        {
            // It has just closed.
        }

        Console.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} PAUSED: '{front}' is in front, not MessageFlow. Nothing typed; run stopped.");
        Console.Out.Flush();
        Environment.Exit(7);
    }

    /// <summary>Brings a MessageFlow window to the front without any keystroke.</summary>
    public static void BringToFront(IntPtr handle)
    {
        var front = GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        var here = GetCurrentThreadId();
        var attached = front != 0 && front != here && AttachThreadInput(here, front, true);
        SetForegroundWindow(handle);
        if (attached)
        {
            AttachThreadInput(here, front, false);
        }

        // Windows can refuse the front to a program started in the background. Folding and
        // reopening our own window activates it; no other program's window is touched.
        Thread.Sleep(150);
        if (Owner(NativeMethods.GetForegroundWindow()) != ProcessId && Owner(handle) == ProcessId)
        {
            ShowWindow(handle, 6);
            Thread.Sleep(300);
            ShowWindow(handle, 9);
            Thread.Sleep(500);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr handle, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint from, uint to, bool attach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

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

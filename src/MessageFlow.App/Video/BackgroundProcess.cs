using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MessageFlow.App.Video;

/// <summary>
/// 1.0.13 F4: the converter waits while a video plays on the projector, and Windows ends it with
/// MessageFlow even after a crash.
/// </summary>
internal static partial class BackgroundProcess
{
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint KillOnJobClose = 0x2000;

    // Never closed: Windows closes it, and ends the converter, when MessageFlow ends for any reason.
    private static readonly IntPtr Job = CreateJob();

    public static void EndWithMessageFlow(Process process)
    {
        if (Job != IntPtr.Zero)
        {
            _ = AssignProcessToJobObject(Job, process.Handle);
        }
    }

    public static void Suspend(Process process) => _ = NtSuspendProcess(process.Handle);

    public static void Resume(Process process) => _ = NtResumeProcess(process.Handle);

    private static IntPtr CreateJob()
    {
        var job = CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
        var limits = new ExtendedLimits { LimitFlags = KillOnJobClose };
        if (job != IntPtr.Zero)
        {
            _ = SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>());
        }

        return job;
    }

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION, 64-bit layout (144 bytes).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct ExtendedLimits
    {
        [FieldOffset(16)]
        public uint LimitFlags;
    }

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr CreateJobObjectW(IntPtr attributes, IntPtr name);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits information, uint length);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [LibraryImport("ntdll.dll")]
    private static partial int NtSuspendProcess(IntPtr process);

    [LibraryImport("ntdll.dll")]
    private static partial int NtResumeProcess(IntPtr process);
}

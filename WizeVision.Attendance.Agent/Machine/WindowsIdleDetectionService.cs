using System.Runtime.InteropServices;

namespace WizeVision.Attendance.Agent.Machine;

/// <summary>
/// Windows implementation for detecting user idle time.
/// Uses GetLastInputInfo from user32.dll.
/// This checks keyboard and mouse inactivity for the current Windows session.
/// </summary>
public sealed class WindowsIdleDetectionService : IIdleDetectionService
{
    public TimeSpan GetIdleTime()
    {
        var lastInputInfo = new LastInputInfo
        {
            CbSize = (uint)Marshal.SizeOf<LastInputInfo>()
        };

        if (!GetLastInputInfo(ref lastInputInfo))
        {
            return TimeSpan.Zero;
        }

        var currentTick = unchecked((uint)Environment.TickCount);
        var idleMilliseconds = unchecked(currentTick - lastInputInfo.DwTime);

        return TimeSpan.FromMilliseconds(idleMilliseconds);
    }

    public bool IsIdle(TimeSpan threshold)
    {
        if (threshold <= TimeSpan.Zero)
            return false;

        return GetIdleTime() >= threshold;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetLastInputInfo(
        ref LastInputInfo lastInputInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint CbSize;
        public uint DwTime;
    }
}
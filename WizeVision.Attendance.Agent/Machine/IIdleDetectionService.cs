namespace WizeVision.Attendance.Agent.Machine;

/// <summary>
/// Provides Windows user idle information.
/// This is used to detect inactivity and trigger idle lock.
/// </summary>
public interface IIdleDetectionService
{
    /// <summary>
    /// Returns how long the current Windows user has been idle.
    /// Keyboard and mouse activity reset this timer.
    /// </summary>
    TimeSpan GetIdleTime();

    /// <summary>
    /// Returns true when the user has been idle for at least the given threshold.
    /// </summary>
    bool IsIdle(TimeSpan threshold);
}
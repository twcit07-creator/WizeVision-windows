namespace WizeVision.Attendance.Agent.Core;

/// <summary>
/// Represents the local Windows agent state.
/// This state controls UI behavior, timers, lock screen, and background workers.
/// Backend attendance status is handled separately through API events.
/// </summary>
public enum AppState
{
    /// <summary>
    /// App has started but user has not logged in.
    /// Login window should be visible.
    /// </summary>
    LoggedOut = 0,

    /// <summary>
    /// User is authenticated and actively working.
    /// Heartbeat should run.
    /// Idle monitoring should run.
    /// </summary>
    Working = 1,

    /// <summary>
    /// User crossed idle threshold.
    /// Lock/idle reason window should be visible.
    /// Auto-checkout timer should run.
    /// </summary>
    IdleLocked = 2,

    /// <summary>
    /// User was auto checked-out after idle timeout.
    /// App should require login/resume flow.
    /// </summary>
    AutoCheckedOut = 3,

    /// <summary>
    /// User manually checked out or the workday ended.
    /// </summary>
    CheckedOut = 4,

    /// <summary>
    /// App is starting services, database, and configuration.
    /// </summary>
    Starting = 5,

    /// <summary>
    /// App hit a critical error and cannot continue safely.
    /// </summary>
    Error = 6,

    /// <summary>
    /// User manually started a break session.
    /// </summary>
    OnBreak = 7,

    ResumePending = 8,
}
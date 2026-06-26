namespace WizeVision.Attendance.Agent.Data.Entities;

/// <summary>
/// Local representation of the current/previous Windows attendance session.
/// This is used for recovery after app restart, offline mode, and auto-checkout resume flow.
/// 
/// All timestamps are stored as UTC ISO-8601 strings.
/// UI display can convert them to IST later.
/// </summary>
public sealed class LocalSessionEntity
{
    public Guid Id { get; set; }

    public Guid EmployeeId { get; set; }

    public string EmployeeCode { get; set; } = string.Empty;

    public string EmployeeName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Role { get; set; }

    public string? Department { get; set; }

    public string MachineIdentifier { get; set; } = string.Empty;

    public string MachineName { get; set; } = string.Empty;

    /// <summary>
    /// Local app state as string:
    /// Working, IdleLocked, AutoCheckedOut, CheckedOut, LoggedOut.
    /// </summary>
    public string Status { get; set; } = "Working";

    /// <summary>
    /// UTC ISO-8601 check-in/login time.
    /// </summary>
    public string CheckInTimeUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 checkout time, when available.
    /// </summary>
    public string? CheckOutTimeUtc { get; set; }

    /// <summary>
    /// UTC ISO-8601 last known heartbeat time.
    /// </summary>
    public string? LastHeartbeatTimeUtc { get; set; }

    /// <summary>
    /// UTC ISO-8601 time when current idle started.
    /// Used for idle-end and auto-checkout recovery.
    /// </summary>
    public string? CurrentIdleStartUtc { get; set; }

    /// <summary>
    /// True when the session was created while backend was unreachable.
    /// </summary>
    public bool IsOfflineSession { get; set; }

    /// <summary>
    /// True when local app auto-checked out the user after idle timeout.
    /// Used after app restart/login to decide whether resume flow is needed.
    /// </summary>
    public bool RequiresResumeReason { get; set; }

    /// <summary>
    /// UTC ISO-8601 creation timestamp.
    /// </summary>
    public string CreatedAtUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 last update timestamp.
    /// </summary>
    public string UpdatedAtUtc { get; set; } = string.Empty;
}
namespace WizeVision.Attendance.Agent.Data.Entities;

/// <summary>
/// Stores local idle periods for recovery, diagnostics, and offline sync.
/// 
/// All timestamps are stored as UTC ISO-8601 strings.
/// Backend/database timestamps must remain UTC.
/// UI can format them to IST later.
/// </summary>
public sealed class IdleEventEntity
{
    public Guid Id { get; set; }

    public Guid LocalSessionId { get; set; }

    public string MachineIdentifier { get; set; } = string.Empty;

    public string MachineName { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 time when idle started.
    /// </summary>
    public string IdleStartTimeUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 time when user returned.
    /// Null while idle is still open.
    /// </summary>
    public string? ReturnTimeUtc { get; set; }

    /// <summary>
    /// Reason selected by user after returning.
    /// Example:
    /// LUNCH_BREAK, IN_MEETING, PROJECT_DISCUSSION.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Duration in seconds.
    /// Calculated when idle event is closed.
    /// </summary>
    public int? DurationSeconds { get; set; }

    /// <summary>
    /// True if this idle event ended in auto-checkout.
    /// </summary>
    public bool EndedByAutoCheckout { get; set; }

    /// <summary>
    /// True when idle-start was accepted by backend or synced later.
    /// </summary>
    public bool IdleStartSynced { get; set; }

    /// <summary>
    /// True when idle-end was accepted by backend or synced later.
    /// </summary>
    public bool IdleEndSynced { get; set; }

    /// <summary>
    /// UTC ISO-8601 creation timestamp.
    /// </summary>
    public string CreatedAtUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 last update timestamp.
    /// </summary>
    public string UpdatedAtUtc { get; set; } = string.Empty;
}
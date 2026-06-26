namespace WizeVision.Attendance.Agent.Data.Entities;

/// <summary>
/// Stores API events that could not be sent because of network/server unavailability.
/// 
/// Important:
/// - 401 Unauthorized must NOT be queued.
/// - 400/403/422 business errors must NOT be queued.
/// - Only network/timeout/server unavailable cases should create offline queue records.
/// 
/// All timestamps are stored as UTC ISO-8601 strings.
/// </summary>
public sealed class OfflineQueueEntity
{
    public Guid Id { get; set; }

    /// <summary>
    /// Backend endpoint path.
    /// Example:
    /// /attendance/event
    /// /attendance/idle-start
    /// /attendance/idle-end
    /// /attendance/auto-checkout
    /// </summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>
    /// Serialized request payload JSON.
    /// Must contain enough information to convert into backend sync event later.
    /// </summary>
    public string PayloadJson { get; set; } = string.Empty;

    /// <summary>
    /// Local machine identifier used at the time event was queued.
    /// </summary>
    public string MachineIdentifier { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 event occurrence time.
    /// This is the real attendance event time, not queue creation time.
    /// </summary>
    public string EventTimeUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 time when queue item was created locally.
    /// </summary>
    public string CreatedAtUtc { get; set; } = string.Empty;

    /// <summary>
    /// UTC ISO-8601 last sync attempt time.
    /// </summary>
    public string? LastAttemptAtUtc { get; set; }

    public int AttemptCount { get; set; }

    /// <summary>
    /// Last failure/error message for diagnostics.
    /// Do not store tokens or sensitive headers here.
    /// </summary>
    public string? LastError { get; set; }

    public bool IsSynced { get; set; }

    /// <summary>
    /// UTC ISO-8601 time when item synced successfully.
    /// </summary>
    public string? SyncedAtUtc { get; set; }
}
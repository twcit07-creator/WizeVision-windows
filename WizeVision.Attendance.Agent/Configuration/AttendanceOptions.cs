namespace WizeVision.Attendance.Agent.Configuration;

public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    /// <summary>
    /// User is considered idle after this many seconds.
    /// Example: 180 seconds = 3 minutes.
    /// </summary>
    public int IdleThresholdSeconds { get; init; } = 180;

    /// <summary>
    /// User is auto checked-out after this many minutes of idle lock.
    /// Example: 30 minutes.
    /// </summary>
    public int AutoCheckoutMinutes { get; init; } = 30;

    /// <summary>
    /// Warning popup appears this many minutes before auto-checkout.
    /// Example: if auto-checkout is 30 and warning is 5, warning appears at 25 minutes.
    /// </summary>
    public int WarningBeforeAutoCheckoutMinutes { get; init; } = 5;

    /// <summary>
    /// Heartbeat interval while user is working.
    /// </summary>
    public int HeartbeatIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// Offline queue sync interval.
    /// </summary>
    public int SyncIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// Maximum retry attempts for offline queued events.
    /// Auth/business errors are not treated as offline retries.
    /// </summary>
    public int OfflineMaxAttempts { get; init; } = 25;

    public void Validate()
    {
        if (IdleThresholdSeconds <= 0)
            throw new InvalidOperationException("Attendance:IdleThresholdSeconds must be greater than zero.");

        if (AutoCheckoutMinutes <= 0)
            throw new InvalidOperationException("Attendance:AutoCheckoutMinutes must be greater than zero.");

        if (WarningBeforeAutoCheckoutMinutes <= 0)
            throw new InvalidOperationException("Attendance:WarningBeforeAutoCheckoutMinutes must be greater than zero.");

        if (WarningBeforeAutoCheckoutMinutes >= AutoCheckoutMinutes)
            throw new InvalidOperationException("Attendance:WarningBeforeAutoCheckoutMinutes must be less than AutoCheckoutMinutes.");

        if (HeartbeatIntervalSeconds <= 0)
            throw new InvalidOperationException("Attendance:HeartbeatIntervalSeconds must be greater than zero.");

        if (SyncIntervalSeconds <= 0)
            throw new InvalidOperationException("Attendance:SyncIntervalSeconds must be greater than zero.");

        if (OfflineMaxAttempts <= 0)
            throw new InvalidOperationException("Attendance:OfflineMaxAttempts must be greater than zero.");
    }
}
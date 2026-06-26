namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Central clock service.
/// 
/// Rule:
/// - Backend/database/API timestamps must use UTC.
/// - UI/diagnostics may format UTC into company timezone such as Asia/Kolkata.
/// </summary>
public interface IClockService
{
    /// <summary>
    /// Current UTC time.
    /// Use this for all backend payloads and local database timestamps.
    /// </summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>
    /// Converts UTC time into the configured company timezone.
    /// Example: Asia/Kolkata.
    /// </summary>
    DateTimeOffset ToCompanyTime(DateTimeOffset utcTime);

    /// <summary>
    /// Formats UTC time for UI/diagnostics display.
    /// This must not be used for backend payloads.
    /// </summary>
    string FormatCompanyDateTime(DateTimeOffset utcTime);

    /// <summary>
    /// Formats UTC time as time-only for UI.
    /// Example: 11:35 AM.
    /// </summary>
    string FormatCompanyTime(DateTimeOffset utcTime);

    /// <summary>
    /// Converts any DateTimeOffset to normalized UTC ISO-8601 string.
    /// </summary>
    string ToUtcIso(DateTimeOffset value);
}
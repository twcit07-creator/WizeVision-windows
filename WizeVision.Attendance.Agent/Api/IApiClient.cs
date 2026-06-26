using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;

namespace WizeVision.Attendance.Agent.Api;

/// <summary>
/// Strongly-typed backend API client.
/// 
/// Important rules:
/// - 401 Unauthorized is handled by ApiClient using refresh token once.
/// - If refresh fails, ApiClient throws SessionExpiredException.
/// - 400/403/422 throw ApiRequestException and must not be queued as offline.
/// - Network/timeouts may be queued offline by higher services.
/// </summary>
public interface IApiClient
{
    /// <summary>
    /// Returns true when backend is reachable.
    /// Uses GET /api/v1/attendance/idle-reasons.
    /// </summary>
    Task<bool> IsApiOnlineAsync(
        CancellationToken ct = default);

    /// <summary>
    /// PIN login for Windows attendance app.
    /// Endpoint:
    /// POST /api/v1/attendance/auth/pin-login
    /// </summary>
    Task<PinLoginResponse> PinLoginAsync(
        string email,
        string pin,
        CancellationToken ct = default);

    /// <summary>
    /// Refreshes access token using refresh token.
    /// Endpoint:
    /// POST /api/v1/auth/refresh
    /// Header:
    /// X-Refresh-Token
    /// </summary>
    Task<bool> RefreshAccessTokenAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Sends generic attendance event.
    /// Endpoint:
    /// POST /api/v1/attendance/event
    /// </summary>
    Task SendAttendanceEventAsync(
        AttendanceEventType eventType,
        DateTimeOffset eventTimeUtc,
        string? notes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Sends heartbeat while user is working.
    /// Endpoint:
    /// POST /api/v1/attendance/heartbeat
    /// </summary>
    Task SendHeartbeatAsync(
        DateTimeOffset heartbeatTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Sends idle-start event.
    /// Endpoint:
    /// POST /api/v1/attendance/idle-start
    /// </summary>
    Task SendIdleStartAsync(
        DateTimeOffset idleStartActualUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Sends idle-end event.
    /// Endpoint:
    /// POST /api/v1/attendance/idle-end
    /// </summary>
    Task SendIdleEndAsync(
        DateTimeOffset returnTimeUtc,
        IdleReason reason,
        CancellationToken ct = default);

    /// <summary>
    /// Sends auto-checkout event.
    /// Endpoint:
    /// POST /api/v1/attendance/auto-checkout
    /// </summary>
    Task SendAutoCheckoutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Sends resume request after local auto-checkout.
    /// Endpoint:
    /// POST /api/v1/attendance/resume
    /// </summary>
    Task<ResumeResponse> SendResumeAsync(
        DateTimeOffset resumeTimeUtc,
        IdleReason reason,
        CancellationToken ct = default);

    /// <summary>
    /// Sends queued offline events.
    /// Endpoint:
    /// POST /api/v1/attendance/sync
    /// </summary>
    Task<OfflineSyncResponse> SyncOfflineEventsAsync(
        IReadOnlyList<OfflineSyncEvent> events,
        CancellationToken ct = default);
}
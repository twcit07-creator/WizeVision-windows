using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Data.Entities;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Manages the local logged-in employee session.
/// 
/// Important:
/// - Authentication tokens are handled by ISecureTokenStore.
/// - Local employee/session data is handled here.
/// - Backend timestamps remain UTC.
/// </summary>
public interface ISessionService
{
    /// <summary>
    /// Currently loaded local session, if available.
    /// </summary>
    LocalSessionEntity? CurrentSession { get; }

    /// <summary>
    /// Returns true when a local working/idle/auto-checkout session exists.
    /// </summary>
    bool HasActiveSession { get; }

    /// <summary>
    /// Creates a fresh local session after successful PIN login.
    /// This should be called only after backend login succeeds.
    /// </summary>
    Task<LocalSessionEntity> CreateSessionAfterLoginAsync(
        PinLoginResponse loginResponse,
        bool isOfflineSession,
        CancellationToken ct = default);

    /// <summary>
    /// Loads the latest active local session from SQLite.
    /// Used during app startup/recovery.
    /// </summary>
    Task<LocalSessionEntity?> LoadActiveSessionAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Auto checkout for unfinished session.
    /// </summary>
    Task MarkSpecificSessionCheckedOutAsync(
    Guid localSessionId,
    DateTimeOffset checkoutTimeUtc,
    CancellationToken ct = default);

    /// <summary>
    /// Loads a local session that requires resume reason after auto-checkout.
    /// </summary>
    Task<LocalSessionEntity?> LoadSessionRequiringResumeAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Updates current session status.
    /// Example:
    /// Working, IdleLocked, AutoCheckedOut, CheckedOut.
    /// </summary>
    Task UpdateStatusAsync(
        string status,
        CancellationToken ct = default);

    /// <summary>
    /// Updates last heartbeat time for current local session.
    /// </summary>
    Task UpdateLastHeartbeatAsync(
        DateTimeOffset heartbeatTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Marks current session idle locally.
    /// </summary>
    Task MarkIdleStartedAsync(
        DateTimeOffset idleStartUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Clears current idle state locally after successful idle-end.
    /// </summary>
    Task ClearIdleAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Marks the current session as requiring resume after auto-checkout.
    /// </summary>
    Task MarkAutoCheckedOutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Clears stale local resume-required state.
    /// Used when backend rejects /resume with 422 because no backend auto-checkout exists.
    /// </summary>
    Task ClearResumeRequiredAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Marks current session checked out locally.
    /// </summary>
    Task MarkCheckedOutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Clears only in-memory session reference.
    /// Does not delete database history.
    /// </summary>
    void ClearCurrentSession();
}
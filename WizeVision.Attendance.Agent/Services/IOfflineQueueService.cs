using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Handles local offline event queue.
/// 
/// Important rules:
/// - Queue only network/server-unreachable failures.
/// - Never queue 401 Unauthorized.
/// - Never queue 400/403/422 business/API errors.
/// </summary>
public interface IOfflineQueueService
{
    /// <summary>
    /// Queues a generic attendance event for later sync.
    /// </summary>
    Task QueueAttendanceEventAsync(
        AttendanceEventType eventType,
        DateTimeOffset eventTimeUtc,
        string? notes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Queues idle-start event for later sync.
    /// </summary>
    Task QueueIdleStartAsync(
        DateTimeOffset idleStartUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Queues idle-end event for later sync.
    /// </summary>
    Task QueueIdleEndAsync(
        DateTimeOffset returnTimeUtc,
        IdleReason reason,
        CancellationToken ct = default);

    /// <summary>
    /// Queues auto-checkout event for later sync.
    /// </summary>
    Task QueueAutoCheckoutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Gets pending queue count for diagnostics.
    /// </summary>
    Task<int> GetPendingCountAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Converts local queue rows into backend sync DTOs.
    /// Used by SyncWorker.
    /// </summary>
    Task<IReadOnlyList<OfflineSyncEvent>> GetPendingSyncEventsAsync(
        int maxAttempts,
        int take,
        CancellationToken ct = default);

    /// <summary>
    /// Marks one local offline item as synced.
    /// </summary>
    Task MarkSyncedAsync(
        Guid queueItemId,
        DateTimeOffset syncedAtUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Increments retry attempt after network/server failure.
    /// </summary>
    Task MarkAttemptFailedAsync(
        Guid queueItemId,
        string error,
        DateTimeOffset attemptedAtUtc,
        CancellationToken ct = default);
}
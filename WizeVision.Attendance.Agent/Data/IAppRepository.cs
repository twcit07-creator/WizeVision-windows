using WizeVision.Attendance.Agent.Data.Entities;

namespace WizeVision.Attendance.Agent.Data;

public interface IAppRepository
{
    // -------------------------
    // Database
    // -------------------------

    Task EnsureDatabaseAsync(
        CancellationToken ct = default);

    // -------------------------
    // Local Session
    // -------------------------

    Task<LocalSessionEntity?> GetLatestSessionAsync(
        CancellationToken ct = default);

    Task<LocalSessionEntity?> GetActiveSessionAsync(
        CancellationToken ct = default);

    Task<LocalSessionEntity?> GetSessionRequiringResumeAsync(
        CancellationToken ct = default);

    Task AddSessionAsync(
        LocalSessionEntity session,
        CancellationToken ct = default);

    Task UpdateSessionAsync(
        LocalSessionEntity session,
        CancellationToken ct = default);

    Task ClearResumeRequiredAsync(
        Guid sessionId,
        CancellationToken ct = default);

    Task MarkSessionCheckedOutAsync(
        Guid sessionId,
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default);

    // -------------------------
    // Idle Events
    // -------------------------

    Task AddIdleEventAsync(
        IdleEventEntity idleEvent,
        CancellationToken ct = default);

    Task<IdleEventEntity?> GetOpenIdleEventAsync(
        Guid localSessionId,
        CancellationToken ct = default);

    Task UpdateIdleEventAsync(
        IdleEventEntity idleEvent,
        CancellationToken ct = default);

    Task MarkOpenIdleEventAutoCheckedOutAsync(
        Guid localSessionId,
        DateTimeOffset autoCheckoutTimeUtc,
        CancellationToken ct = default);

    // -------------------------
    // Offline Queue
    // -------------------------

    Task AddOfflineQueueItemAsync(
        OfflineQueueEntity item,
        CancellationToken ct = default);

    Task<IReadOnlyList<OfflineQueueEntity>> GetPendingOfflineItemsAsync(
        int maxAttempts,
        int take,
        CancellationToken ct = default);

    Task MarkOfflineItemSyncedAsync(
        Guid queueItemId,
        DateTimeOffset syncedAtUtc,
        CancellationToken ct = default);

    Task IncrementOfflineAttemptAsync(
        Guid queueItemId,
        string error,
        DateTimeOffset attemptedAtUtc,
        CancellationToken ct = default);

    Task<int> GetPendingOfflineCountAsync(
        CancellationToken ct = default);

    Task DeleteSyncedOfflineItemsOlderThanAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken ct = default);
}
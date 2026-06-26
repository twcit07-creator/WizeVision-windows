using Microsoft.EntityFrameworkCore;
using WizeVision.Attendance.Agent.Data.Entities;

namespace WizeVision.Attendance.Agent.Data;

public sealed class AppRepository : IAppRepository
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

    public AppRepository(
        IDbContextFactory<AppDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    // -------------------------
    // Database
    // -------------------------

    public async Task EnsureDatabaseAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        await db.Database.EnsureCreatedAsync(ct);
    }

    // -------------------------
    // Local Session
    // -------------------------

    public async Task<LocalSessionEntity?> GetLatestSessionAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.LocalSessions
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<LocalSessionEntity?> GetActiveSessionAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.LocalSessions
            .AsNoTracking()
            .Where(x =>
                x.Status == "Working" ||
                x.Status == "OnBreak" ||
                x.Status == "IdleLocked" ||
                x.Status == "AutoCheckedOut")
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<LocalSessionEntity?> GetSessionRequiringResumeAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.LocalSessions
            .AsNoTracking()
            .Where(x => x.RequiresResumeReason)
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddSessionAsync(
        LocalSessionEntity session,
        CancellationToken ct = default)
    {
        if (session.Id == Guid.Empty)
            session.Id = Guid.NewGuid();

        var now = ToUtcIso(DateTimeOffset.UtcNow);

        if (string.IsNullOrWhiteSpace(session.CreatedAtUtc))
            session.CreatedAtUtc = now;

        session.UpdatedAtUtc = now;

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        db.LocalSessions.Add(session);

        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateSessionAsync(
        LocalSessionEntity session,
        CancellationToken ct = default)
    {
        session.UpdatedAtUtc = ToUtcIso(DateTimeOffset.UtcNow);

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        db.LocalSessions.Update(session);

        await db.SaveChangesAsync(ct);
    }

    public async Task ClearResumeRequiredAsync(
        Guid sessionId,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var session = await db.LocalSessions
            .FirstOrDefaultAsync(x => x.Id == sessionId, ct);

        if (session is null)
            return;

        session.RequiresResumeReason = false;
        session.CurrentIdleStartUtc = null;
        session.UpdatedAtUtc = ToUtcIso(DateTimeOffset.UtcNow);

        await db.SaveChangesAsync(ct);
    }

    public async Task MarkSessionCheckedOutAsync(
        Guid sessionId,
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var session = await db.LocalSessions
            .FirstOrDefaultAsync(x => x.Id == sessionId, ct);

        if (session is null)
            return;

        session.Status = "CheckedOut";
        session.CheckOutTimeUtc = ToUtcIso(checkoutTimeUtc);
        session.CurrentIdleStartUtc = null;
        session.RequiresResumeReason = false;
        session.UpdatedAtUtc = ToUtcIso(DateTimeOffset.UtcNow);

        await db.SaveChangesAsync(ct);
    }

    // -------------------------
    // Idle Events
    // -------------------------

    public async Task AddIdleEventAsync(
        IdleEventEntity idleEvent,
        CancellationToken ct = default)
    {
        if (idleEvent.Id == Guid.Empty)
            idleEvent.Id = Guid.NewGuid();

        var now = ToUtcIso(DateTimeOffset.UtcNow);

        if (string.IsNullOrWhiteSpace(idleEvent.CreatedAtUtc))
            idleEvent.CreatedAtUtc = now;

        idleEvent.UpdatedAtUtc = now;

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        db.IdleEvents.Add(idleEvent);

        await db.SaveChangesAsync(ct);
    }

    public async Task<IdleEventEntity?> GetOpenIdleEventAsync(
        Guid localSessionId,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.IdleEvents
            .AsNoTracking()
            .Where(x =>
                x.LocalSessionId == localSessionId &&
                x.ReturnTimeUtc == null)
            .OrderByDescending(x => x.IdleStartTimeUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task UpdateIdleEventAsync(
        IdleEventEntity idleEvent,
        CancellationToken ct = default)
    {
        idleEvent.UpdatedAtUtc = ToUtcIso(DateTimeOffset.UtcNow);

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        db.IdleEvents.Update(idleEvent);

        await db.SaveChangesAsync(ct);
    }

    public async Task MarkOpenIdleEventAutoCheckedOutAsync(
        Guid localSessionId,
        DateTimeOffset autoCheckoutTimeUtc,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var idleEvent = await db.IdleEvents
            .Where(x =>
                x.LocalSessionId == localSessionId &&
                x.ReturnTimeUtc == null)
            .OrderByDescending(x => x.IdleStartTimeUtc)
            .FirstOrDefaultAsync(ct);

        if (idleEvent is null)
            return;

        var autoCheckoutIso = ToUtcIso(autoCheckoutTimeUtc);

        idleEvent.ReturnTimeUtc = autoCheckoutIso;
        idleEvent.EndedByAutoCheckout = true;
        idleEvent.DurationSeconds = CalculateDurationSeconds(
            idleEvent.IdleStartTimeUtc,
            autoCheckoutIso);
        idleEvent.UpdatedAtUtc = ToUtcIso(DateTimeOffset.UtcNow);

        await db.SaveChangesAsync(ct);
    }

    // -------------------------
    // Offline Queue
    // -------------------------

    public async Task AddOfflineQueueItemAsync(
        OfflineQueueEntity item,
        CancellationToken ct = default)
    {
        if (item.Id == Guid.Empty)
            item.Id = Guid.NewGuid();

        var now = ToUtcIso(DateTimeOffset.UtcNow);

        if (string.IsNullOrWhiteSpace(item.CreatedAtUtc))
            item.CreatedAtUtc = now;

        if (string.IsNullOrWhiteSpace(item.EventTimeUtc))
            item.EventTimeUtc = now;

        item.IsSynced = false;

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        db.OfflineQueue.Add(item);

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OfflineQueueEntity>> GetPendingOfflineItemsAsync(
        int maxAttempts,
        int take,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.OfflineQueue
            .AsNoTracking()
            .Where(x =>
                !x.IsSynced &&
                x.AttemptCount < maxAttempts)
            .OrderBy(x => x.EventTimeUtc)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task MarkOfflineItemSyncedAsync(
        Guid queueItemId,
        DateTimeOffset syncedAtUtc,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var item = await db.OfflineQueue
            .FirstOrDefaultAsync(x => x.Id == queueItemId, ct);

        if (item is null)
            return;

        item.IsSynced = true;
        item.SyncedAtUtc = ToUtcIso(syncedAtUtc);
        item.LastError = null;

        await db.SaveChangesAsync(ct);
    }

    public async Task IncrementOfflineAttemptAsync(
        Guid queueItemId,
        string error,
        DateTimeOffset attemptedAtUtc,
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var item = await db.OfflineQueue
            .FirstOrDefaultAsync(x => x.Id == queueItemId, ct);

        if (item is null)
            return;

        item.AttemptCount += 1;
        item.LastAttemptAtUtc = ToUtcIso(attemptedAtUtc);
        item.LastError = SanitizeError(error);

        await db.SaveChangesAsync(ct);
    }

    public async Task<int> GetPendingOfflineCountAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        return await db.OfflineQueue
            .AsNoTracking()
            .CountAsync(x => !x.IsSynced, ct);
    }

    public async Task DeleteSyncedOfflineItemsOlderThanAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken ct = default)
    {
        var olderThanIso = ToUtcIso(olderThanUtc);

        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

        var oldItems = await db.OfflineQueue
            .Where(x =>
                x.IsSynced &&
                x.SyncedAtUtc != null &&
                string.Compare(x.SyncedAtUtc, olderThanIso, StringComparison.Ordinal) < 0)
            .ToListAsync(ct);

        if (oldItems.Count == 0)
            return;

        db.OfflineQueue.RemoveRange(oldItems);

        await db.SaveChangesAsync(ct);
    }

    // -------------------------
    // Helpers
    // -------------------------

    private static string ToUtcIso(DateTimeOffset value)
    {
        return value
            .ToUniversalTime()
            .ToString("O");
    }

    private static int? CalculateDurationSeconds(
        string startUtc,
        string endUtc)
    {
        if (!DateTimeOffset.TryParse(startUtc, out var start))
            return null;

        if (!DateTimeOffset.TryParse(endUtc, out var end))
            return null;

        var seconds = (int)Math.Max(
            0,
            (end.ToUniversalTime() - start.ToUniversalTime()).TotalSeconds);

        return seconds;
    }

    private static string SanitizeError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "Unknown error.";

        var clean = error
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        return clean.Length <= 1000
            ? clean
            : clean[..1000];
    }
}
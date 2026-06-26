using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Data;
using WizeVision.Attendance.Agent.Data.Entities;
using WizeVision.Attendance.Agent.Machine;
using WizeVision.Attendance.Agent.Utilities;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Stores attendance events locally when backend/network is unavailable.
/// 
/// Important:
/// This service must only be used for network/server-unreachable failures.
/// Never queue 401, 400, 403, or 422.
/// </summary>
public sealed class OfflineQueueService : IOfflineQueueService
{
    private readonly IAppRepository _repository;
    private readonly IMachineIdentityService _machineIdentity;
    private readonly IClockService _clock;
    private readonly ILogger<OfflineQueueService> _logger;

    public OfflineQueueService(
        IAppRepository repository,
        IMachineIdentityService machineIdentity,
        IClockService clock,
        ILogger<OfflineQueueService> logger)
    {
        _repository = repository;
        _machineIdentity = machineIdentity;
        _clock = clock;
        _logger = logger;
    }

    public async Task QueueAttendanceEventAsync(
        AttendanceEventType eventType,
        DateTimeOffset eventTimeUtc,
        string? notes = null,
        CancellationToken ct = default)
    {
        var normalizedTime = eventTimeUtc.ToUniversalTime();

        var payload = new AttendanceEventRequest
        {
            EventType = eventType,
            EventTime = normalizedTime,
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            Notes = notes
        };

        await AddQueueItemAsync(
            endpoint: "/attendance/event",
            payload: payload,
            eventTimeUtc: normalizedTime,
            ct: ct);

        _logger.LogWarning(
            "Queued offline attendance event. EventType={EventType}, EventTimeUtc={EventTimeUtc}",
            eventType,
            _clock.ToUtcIso(normalizedTime));
    }

    public async Task QueueIdleStartAsync(
        DateTimeOffset idleStartUtc,
        CancellationToken ct = default)
    {
        var normalizedTime = idleStartUtc.ToUniversalTime();

        var payload = new IdleStartRequest
        {
            IdleStartActual = normalizedTime,
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await AddQueueItemAsync(
            endpoint: "/attendance/idle-start",
            payload: payload,
            eventTimeUtc: normalizedTime,
            ct: ct);

        _logger.LogWarning(
            "Queued offline idle-start. IdleStartUtc={IdleStartUtc}",
            _clock.ToUtcIso(normalizedTime));
    }

    public async Task QueueIdleEndAsync(
        DateTimeOffset returnTimeUtc,
        IdleReason reason,
        CancellationToken ct = default)
    {
        var normalizedTime = returnTimeUtc.ToUniversalTime();

        var payload = new IdleEndRequest
        {
            ReturnTime = normalizedTime,
            Reason = reason,
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await AddQueueItemAsync(
            endpoint: "/attendance/idle-end",
            payload: payload,
            eventTimeUtc: normalizedTime,
            ct: ct);

        _logger.LogWarning(
            "Queued offline idle-end. ReturnTimeUtc={ReturnTimeUtc}, Reason={Reason}",
            _clock.ToUtcIso(normalizedTime),
            reason);
    }

    public async Task QueueAutoCheckoutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default)
    {
        var normalizedTime = checkoutTimeUtc.ToUniversalTime();

        var payload = new AutoCheckoutRequest
        {
            CheckoutTime = normalizedTime,
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await AddQueueItemAsync(
            endpoint: "/attendance/auto-checkout",
            payload: payload,
            eventTimeUtc: normalizedTime,
            ct: ct);

        _logger.LogWarning(
            "Queued offline auto-checkout. CheckoutTimeUtc={CheckoutTimeUtc}",
            _clock.ToUtcIso(normalizedTime));
    }

    public Task<int> GetPendingCountAsync(
        CancellationToken ct = default)
    {
        return _repository.GetPendingOfflineCountAsync(ct);
    }

    public async Task<IReadOnlyList<OfflineSyncEvent>> GetPendingSyncEventsAsync(
        int maxAttempts,
        int take,
        CancellationToken ct = default)
    {
        var pendingItems = await _repository.GetPendingOfflineItemsAsync(
            maxAttempts,
            take,
            ct);

        var syncEvents = new List<OfflineSyncEvent>();

        foreach (var item in pendingItems)
        {
            try
            {
                var syncEvent = ConvertToSyncEvent(item);
                syncEvents.Add(syncEvent);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Invalid offline queue item. QueueItemId={QueueItemId}, Endpoint={Endpoint}",
                    item.Id,
                    item.Endpoint);

                await _repository.IncrementOfflineAttemptAsync(
                    item.Id,
                    $"Invalid offline item: {ex.Message}",
                    _clock.UtcNow,
                    ct);
            }
        }

        return syncEvents;
    }

    public Task MarkSyncedAsync(
        Guid queueItemId,
        DateTimeOffset syncedAtUtc,
        CancellationToken ct = default)
    {
        return _repository.MarkOfflineItemSyncedAsync(
            queueItemId,
            syncedAtUtc.ToUniversalTime(),
            ct);
    }

    public Task MarkAttemptFailedAsync(
        Guid queueItemId,
        string error,
        DateTimeOffset attemptedAtUtc,
        CancellationToken ct = default)
    {
        return _repository.IncrementOfflineAttemptAsync(
            queueItemId,
            error,
            attemptedAtUtc.ToUniversalTime(),
            ct);
    }

    private async Task AddQueueItemAsync<TPayload>(
        string endpoint,
        TPayload payload,
        DateTimeOffset eventTimeUtc,
        CancellationToken ct)
    {
        var now = _clock.UtcNow;

        var item = new OfflineQueueEntity
        {
            Id = Guid.NewGuid(),
            Endpoint = endpoint,
            PayloadJson = JsonDefaults.Serialize(payload),
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            EventTimeUtc = _clock.ToUtcIso(eventTimeUtc),
            CreatedAtUtc = _clock.ToUtcIso(now),
            AttemptCount = 0,
            IsSynced = false
        };

        await _repository.AddOfflineQueueItemAsync(
            item,
            ct);
    }

    private OfflineSyncEvent ConvertToSyncEvent(
        OfflineQueueEntity item)
    {
        if (string.IsNullOrWhiteSpace(item.Endpoint))
            throw new InvalidOperationException("Offline item endpoint is missing.");

        var endpoint = NormalizeEndpoint(item.Endpoint);

        return endpoint switch
        {
            "/attendance/event" => ConvertAttendanceEvent(item),
            "/attendance/idle-start" => ConvertIdleStart(item),
            "/attendance/idle-end" => ConvertIdleEnd(item),
            "/attendance/auto-checkout" => ConvertAutoCheckout(item),
            _ => throw new InvalidOperationException($"Unsupported offline endpoint: {item.Endpoint}")
        };
    }

    private static OfflineSyncEvent ConvertAttendanceEvent(
        OfflineQueueEntity item)
    {
        var request = JsonDefaults.Deserialize<AttendanceEventRequest>(
            item.PayloadJson);

        if (request is null)
            throw new InvalidOperationException("Invalid attendance event payload.");

        return new OfflineSyncEvent
        {
            EventType = request.EventType,
            EventTime = request.EventTime.ToUniversalTime(),
            LocalEventId = item.Id.ToString("D"),
            Notes = request.Notes
        };
    }

    private static OfflineSyncEvent ConvertIdleStart(
        OfflineQueueEntity item)
    {
        var request = JsonDefaults.Deserialize<IdleStartRequest>(
            item.PayloadJson);

        if (request is null)
            throw new InvalidOperationException("Invalid idle-start payload.");

        return new OfflineSyncEvent
        {
            EventType = AttendanceEventType.IDLE_START,
            EventTime = request.IdleStartActual.ToUniversalTime(),
            LocalEventId = item.Id.ToString("D"),
            Notes = "Idle started"
        };
    }

    private static OfflineSyncEvent ConvertIdleEnd(
        OfflineQueueEntity item)
    {
        var request = JsonDefaults.Deserialize<IdleEndRequest>(
            item.PayloadJson);

        if (request is null)
            throw new InvalidOperationException("Invalid idle-end payload.");

        return new OfflineSyncEvent
        {
            EventType = AttendanceEventType.IDLE_END,
            EventTime = request.ReturnTime.ToUniversalTime(),
            LocalEventId = item.Id.ToString("D"),
            Notes = $"Reason={request.Reason}"
        };
    }

    private static OfflineSyncEvent ConvertAutoCheckout(
        OfflineQueueEntity item)
    {
        var request = JsonDefaults.Deserialize<AutoCheckoutRequest>(
            item.PayloadJson);

        if (request is null)
            throw new InvalidOperationException("Invalid auto-checkout payload.");

        return new OfflineSyncEvent
        {
            EventType = AttendanceEventType.AUTO_CHECKOUT,
            EventTime = request.CheckoutTime.ToUniversalTime(),
            LocalEventId = item.Id.ToString("D"),
            Notes = request.Reason
        };
    }

    private static string NormalizeEndpoint(string endpoint)
    {
        var clean = endpoint.Trim();

        if (!clean.StartsWith("/", StringComparison.Ordinal))
            clean = "/" + clean;

        if (clean.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase))
            clean = clean["/api/v1".Length..];

        return clean;
    }
}
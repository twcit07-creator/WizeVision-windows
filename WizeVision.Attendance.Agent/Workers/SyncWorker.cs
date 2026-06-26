using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using WizeVision.Attendance.Agent.Api;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.Workers;

/// <summary>
/// Periodically syncs locally queued offline attendance events.
/// 
/// Important:
/// - 401 Unauthorized is not treated as offline.
/// - 400/403/422 business errors are not treated as network failures.
/// - Only real network/server failures are retried.
/// </summary>
public sealed class SyncWorker : BackgroundService
{
    private const int BatchSize = 25;

    private readonly IApiClient _apiClient;
    private readonly IOfflineQueueService _offlineQueueService;
    private readonly IAppStateService _appStateService;
    private readonly IClockService _clock;
    private readonly AttendanceOptions _attendanceOptions;
    private readonly ILogger<SyncWorker> _logger;

    public SyncWorker(
        IApiClient apiClient,
        IOfflineQueueService offlineQueueService,
        IAppStateService appStateService,
        IClockService clock,
        AttendanceOptions attendanceOptions,
        ILogger<SyncWorker> logger)
    {
        _apiClient = apiClient;
        _offlineQueueService = offlineQueueService;
        _appStateService = appStateService;
        _clock = clock;
        _attendanceOptions = attendanceOptions;
        _logger = logger;

        _attendanceOptions.Validate();
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Sync worker started. IntervalSeconds={IntervalSeconds}",
            _attendanceOptions.SyncIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(_attendanceOptions.SyncIntervalSeconds),
                    stoppingToken);

                await TrySyncAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected sync worker error.");
            }
        }

        _logger.LogInformation("Sync worker stopped.");
    }

    private async Task TrySyncAsync(
        CancellationToken ct)
    {
        var pendingCount = await _offlineQueueService.GetPendingCountAsync(ct);

        if (pendingCount <= 0)
            return;

        _logger.LogInformation(
            "Offline sync check. PendingCount={PendingCount}",
            pendingCount);

        var events = await _offlineQueueService.GetPendingSyncEventsAsync(
            _attendanceOptions.OfflineMaxAttempts,
            BatchSize,
            ct);

        if (events.Count == 0)
            return;

        _logger.LogInformation(
            "Syncing offline attendance events. Count={Count}",
            events.Count);

        try
        {
            var response = await _apiClient.SyncOfflineEventsAsync(
                events,
                ct);

            await ProcessSyncResponseAsync(
                response,
                events,
                ct);
        }
        catch (SessionExpiredException ex)
        {
            _logger.LogWarning(
                ex,
                "Offline sync stopped because session expired. This is not an offline failure.");

            await _appStateService.ForceReloginAsync(
                "Session expired during offline sync. Please login again.",
                ct);
        }
        catch (ApiRequestException ex) when (ex.IsBusinessError)
        {
            _logger.LogWarning(
                ex,
                "Offline sync rejected by backend. Status={Status}, Body={Body}",
                (int)ex.StatusCode,
                ex.ResponseBody);

            foreach (var item in events)
            {
                if (Guid.TryParse(item.LocalEventId, out var queueItemId))
                {
                    await _offlineQueueService.MarkAttemptFailedAsync(
                        queueItemId,
                        $"Backend rejected sync: HTTP {(int)ex.StatusCode}",
                        _clock.UtcNow,
                        ct);
                }
            }
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Offline sync failed because backend/network is unavailable. Will retry later.");

            foreach (var item in events)
            {
                if (Guid.TryParse(item.LocalEventId, out var queueItemId))
                {
                    await _offlineQueueService.MarkAttemptFailedAsync(
                        queueItemId,
                        ex.Message,
                        _clock.UtcNow,
                        ct);
                }
            }
        }
    }

    private async Task ProcessSyncResponseAsync(
        Contracts.OfflineSyncResponse response,
        IReadOnlyList<Contracts.OfflineSyncEvent> sentEvents,
        CancellationToken ct)
    {
        _logger.LogInformation(
            "Offline sync response received. TotalReceived={TotalReceived}, SuccessCount={SuccessCount}, FailedCount={FailedCount}",
            response.TotalReceived,
            response.SuccessCount,
            response.FailedCount);

        if (response.Results.Count > 0)
        {
            foreach (var result in response.Results)
            {
                if (string.IsNullOrWhiteSpace(result.LocalEventId))
                    continue;

                if (!Guid.TryParse(result.LocalEventId, out var queueItemId))
                    continue;

                if (result.Success)
                {
                    await _offlineQueueService.MarkSyncedAsync(
                        queueItemId,
                        _clock.UtcNow,
                        ct);
                }
                else
                {
                    await _offlineQueueService.MarkAttemptFailedAsync(
                        queueItemId,
                        result.Message ?? result.ErrorCode ?? "Backend failed this sync event.",
                        _clock.UtcNow,
                        ct);
                }
            }

            return;
        }

        /*
         * Fallback:
         * If backend returns success counts but no per-item results,
         * mark all as synced only when all sent events succeeded.
         */
        if (response.FailedCount == 0 &&
            response.SuccessCount >= sentEvents.Count)
        {
            foreach (var item in sentEvents)
            {
                if (Guid.TryParse(item.LocalEventId, out var queueItemId))
                {
                    await _offlineQueueService.MarkSyncedAsync(
                        queueItemId,
                        _clock.UtcNow,
                        ct);
                }
            }

            return;
        }

        foreach (var item in sentEvents)
        {
            if (Guid.TryParse(item.LocalEventId, out var queueItemId))
            {
                await _offlineQueueService.MarkAttemptFailedAsync(
                    queueItemId,
                    "Backend sync response did not include per-event result.",
                    _clock.UtcNow,
                    ct);
            }
        }
    }

    private static bool IsNetworkLikeFailure(Exception ex)
    {
        return ex is HttpRequestException ||
               ex is TaskCanceledException ||
               ex is TimeoutException ||
               ex.InnerException is HttpRequestException ||
               ex.InnerException is TaskCanceledException ||
               ex.InnerException is TimeoutException;
    }
}
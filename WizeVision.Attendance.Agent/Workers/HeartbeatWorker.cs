using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using WizeVision.Attendance.Agent.Api;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.Workers;

/// <summary>
/// Sends heartbeat while the employee is in Working state.
/// 
/// Important:
/// - Heartbeat is not queued offline.
/// - If network is unavailable, next heartbeat will retry.
/// - 401 triggers refresh inside ApiClient.
/// - If refresh fails, SessionExpiredException forces re-login.
/// </summary>
public sealed class HeartbeatWorker : BackgroundService
{
    private readonly IApiClient _apiClient;
    private readonly IAppStateService _appStateService;
    private readonly ISessionService _sessionService;
    private readonly IClockService _clock;
    private readonly AttendanceOptions _attendanceOptions;
    private readonly ILogger<HeartbeatWorker> _logger;

    public HeartbeatWorker(
        IApiClient apiClient,
        IAppStateService appStateService,
        ISessionService sessionService,
        IClockService clock,
        AttendanceOptions attendanceOptions,
        ILogger<HeartbeatWorker> logger)
    {
        _apiClient = apiClient;
        _appStateService = appStateService;
        _sessionService = sessionService;
        _clock = clock;
        _attendanceOptions = attendanceOptions;
        _logger = logger;

        _attendanceOptions.Validate();
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Heartbeat worker started. IntervalSeconds={IntervalSeconds}",
            _attendanceOptions.HeartbeatIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(_attendanceOptions.HeartbeatIntervalSeconds),
                    stoppingToken);

                if (!_appStateService.IsWorking)
                    continue;

                await SendHeartbeatAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected heartbeat worker error.");
            }
        }

        _logger.LogInformation("Heartbeat worker stopped.");
    }

    private async Task SendHeartbeatAsync(
        CancellationToken ct)
    {
        var heartbeatTimeUtc = _clock.UtcNow;

        try
        {
            await _apiClient.SendHeartbeatAsync(
                heartbeatTimeUtc,
                ct);

            await _sessionService.UpdateLastHeartbeatAsync(
                heartbeatTimeUtc,
                ct);

            _logger.LogDebug(
                "Heartbeat sent successfully. HeartbeatTimeUtc={HeartbeatTimeUtc}",
                _clock.ToUtcIso(heartbeatTimeUtc));
        }
        catch (SessionExpiredException ex)
        {
            _logger.LogWarning(
                ex,
                "Heartbeat failed because session expired.");

            await _appStateService.ForceReloginAsync(
                "Session expired. Please login again.",
                ct);
        }
        catch (ApiRequestException ex) when (ex.IsBusinessError)
        {
            _logger.LogWarning(
                ex,
                "Heartbeat rejected by backend. Status={Status}, Body={Body}",
                (int)ex.StatusCode,
                ex.ResponseBody);

            await _appStateService.ForceReloginAsync(
                "Heartbeat was rejected by server. Please login again.",
                ct);
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Heartbeat failed due to network/server issue. Will retry on next interval.");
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
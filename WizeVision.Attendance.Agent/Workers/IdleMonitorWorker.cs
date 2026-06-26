using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Services;
using WizeVision.Attendance.Agent.Machine;

namespace WizeVision.Attendance.Agent.Workers;

/// <summary>
/// Monitors Windows keyboard/mouse inactivity.
/// 
/// Responsibilities:
/// - If app is Working and Windows idle time crosses threshold, trigger idle lock.
/// - If app is IdleLocked and idle duration crosses auto-checkout limit, trigger auto-checkout.
/// 
/// Important:
/// This worker does not directly show UI.
/// It calls AppStateService, and UI windows listen to AppStateService events.
/// </summary>
public sealed class IdleMonitorWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly IIdleDetectionService _idleDetectionService;
    private readonly IAppStateService _appStateService;
    private readonly ISessionService _sessionService;
    private readonly IClockService _clock;
    private readonly AttendanceOptions _attendanceOptions;
    private readonly ILogger<IdleMonitorWorker> _logger;

    private bool _idleThresholdAlreadyTriggered;
    private bool _autoCheckoutAlreadyTriggered;
    private bool _warningAlreadyLogged;

    public IdleMonitorWorker(
        IIdleDetectionService idleDetectionService,
        IAppStateService appStateService,
        ISessionService sessionService,
        IClockService clock,
        AttendanceOptions attendanceOptions,
        ILogger<IdleMonitorWorker> logger)
    {
        _idleDetectionService = idleDetectionService;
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
            "Idle monitor worker started. IdleThresholdSeconds={IdleThresholdSeconds}, AutoCheckoutMinutes={AutoCheckoutMinutes}",
            _attendanceOptions.IdleThresholdSeconds,
            _attendanceOptions.AutoCheckoutMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    PollInterval,
                    stoppingToken);

                if (_appStateService.IsWorking)
                {
                    await CheckWorkingIdleAsync(stoppingToken);
                    continue;
                }

                if (_appStateService.IsIdleLocked)
                {
                    await CheckIdleLockedAutoCheckoutAsync(stoppingToken);
                    continue;
                }

                ResetFlags();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected idle monitor worker error.");
            }
        }

        _logger.LogInformation("Idle monitor worker stopped.");
    }

    private async Task CheckWorkingIdleAsync(
        CancellationToken ct)
    {
        _autoCheckoutAlreadyTriggered = false;
        _warningAlreadyLogged = false;

        var idleTime = _idleDetectionService.GetIdleTime();
        var threshold = TimeSpan.FromSeconds(
            _attendanceOptions.IdleThresholdSeconds);

        _logger.LogDebug(
            "Idle check while working. IdleSeconds={IdleSeconds}, ThresholdSeconds={ThresholdSeconds}",
            (int)idleTime.TotalSeconds,
            (int)threshold.TotalSeconds);

        if (idleTime < threshold)
        {
            _idleThresholdAlreadyTriggered = false;
            return;
        }

        if (_idleThresholdAlreadyTriggered)
            return;

        _idleThresholdAlreadyTriggered = true;

        _logger.LogInformation(
            "Idle threshold reached. IdleSeconds={IdleSeconds}",
            (int)idleTime.TotalSeconds);

        await _appStateService.OnIdleThresholdReachedAsync(ct);
    }

    private async Task CheckIdleLockedAutoCheckoutAsync(
        CancellationToken ct)
    {
        _idleThresholdAlreadyTriggered = false;

        var session = _sessionService.CurrentSession;

        if (session is null ||
            string.IsNullOrWhiteSpace(session.CurrentIdleStartUtc))
        {
            _logger.LogWarning(
                "App is IdleLocked but current local session or idle start time is missing.");

            return;
        }

        if (!DateTimeOffset.TryParse(
                session.CurrentIdleStartUtc,
                out var idleStartUtc))
        {
            _logger.LogWarning(
                "Invalid CurrentIdleStartUtc value: {CurrentIdleStartUtc}",
                session.CurrentIdleStartUtc);

            return;
        }

        var nowUtc = _clock.UtcNow;
        var idleDuration = nowUtc.ToUniversalTime() - idleStartUtc.ToUniversalTime();

        var autoCheckoutAfter = TimeSpan.FromMinutes(
            _attendanceOptions.AutoCheckoutMinutes);

        var warningAt = autoCheckoutAfter - TimeSpan.FromMinutes(
            _attendanceOptions.WarningBeforeAutoCheckoutMinutes);

        if (!_warningAlreadyLogged &&
    idleDuration >= warningAt &&
    idleDuration < autoCheckoutAfter)
        {
            _warningAlreadyLogged = true;

            var remaining = autoCheckoutAfter - idleDuration;

            _logger.LogWarning(
                "Auto-checkout warning triggered. RemainingMinutes={RemainingMinutes}, IdleDurationMinutes={IdleDurationMinutes}",
                Math.Max(0, (int)Math.Ceiling(remaining.TotalMinutes)),
                (int)idleDuration.TotalMinutes);

            await _appStateService.OnAutoCheckoutWarningAsync(
                remaining,
                ct);
        }

        if (idleDuration < autoCheckoutAfter)
            return;

        if (_autoCheckoutAlreadyTriggered)
            return;

        _autoCheckoutAlreadyTriggered = true;

        _logger.LogWarning(
            "Auto-checkout threshold reached. IdleDurationMinutes={IdleDurationMinutes}",
            (int)idleDuration.TotalMinutes);

        await _appStateService.OnAutoCheckoutAsync(ct);
    }

    private void ResetFlags()
    {
        _idleThresholdAlreadyTriggered = false;
        _autoCheckoutAlreadyTriggered = false;
        _warningAlreadyLogged = false;
    }
}
using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Central coordinator for the Windows agent state.
/// 
/// This service controls:
/// - Login state
/// - Working state
/// - Idle lock
/// - Auto-checkout warning
/// - Auto-checkout
/// - Resume flow
/// - Forced re-login after session expiry
/// 
/// Important rules:
/// - 401 Unauthorized must force token refresh or re-login.
/// - 400/403/422 must not be treated as offline.
/// - Only network/server-unreachable failures can be queued offline.
/// </summary>
public interface IAppStateService
{
    AppState CurrentState { get; }

    bool IsWorking { get; }

    bool IsIdleLocked { get; }

    bool IsLoggedOut { get; }

    bool IsOnBreak {  get; }

    event EventHandler<AppStateChangedEventArgs>? StateChanged;

    event EventHandler? LoginRequested;

    event EventHandler? LockRequested;

    event EventHandler? UnlockRequested;

    event EventHandler? ResumeReasonRequested;

    event EventHandler<AutoCheckoutWarningEventArgs>? AutoCheckoutWarningRequested;

    event EventHandler<string>? ForceLoginRequested;

    event EventHandler<string>? CriticalMessageRequested;

    Task InitializeAsync(
        CancellationToken ct = default);

    Task OnLoginSucceededAsync(
    PinLoginResponse loginResponse,
    bool isOfflineSession = false,
    CancellationToken ct = default);

    Task OnIdleThresholdReachedAsync(
        CancellationToken ct = default);

    Task OnUserReturnedAsync(
        IdleReason reason,
        CancellationToken ct = default);

    Task OnAutoCheckoutWarningAsync(
        TimeSpan remainingTime,
        CancellationToken ct = default);

    Task OnAutoCheckoutAsync(
        CancellationToken ct = default);

    Task OnResumeRequestedAsync(
        IdleReason reason,
        CancellationToken ct = default);

    Task OnManualCheckoutAsync(
        CancellationToken ct = default);

    Task ForceReloginAsync(
        string reason,
        CancellationToken ct = default);

    Task OnBreakStartAsync(
        CancellationToken ct = default);

    Task OnBreakEndAsync(
        CancellationToken ct = default);

    Task OnAutoCheckoutWarningAcknowledgedAsync(
    CancellationToken ct = default);
}

public sealed class AppStateChangedEventArgs : EventArgs
{
    public AppStateChangedEventArgs(
        AppState oldState,
        AppState newState)
    {
        OldState = oldState;
        NewState = newState;
    }

    public AppState OldState { get; }

    public AppState NewState { get; }
}

public sealed class AutoCheckoutWarningEventArgs : EventArgs
{
    public AutoCheckoutWarningEventArgs(
        TimeSpan remainingTime)
    {
        RemainingTime = remainingTime;
    }

    public TimeSpan RemainingTime { get; }

    public int RemainingMinutes =>
        Math.Max(
            0,
            (int)Math.Ceiling(RemainingTime.TotalMinutes));
}
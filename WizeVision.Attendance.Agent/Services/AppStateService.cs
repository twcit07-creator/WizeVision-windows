using Microsoft.Extensions.Logging;
using System.Diagnostics.Eventing.Reader;
using System.Net.Http;
using WizeVision.Attendance.Agent.Api;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Data.Entities;
using WizeVision.Attendance.Agent.Security;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Central state coordinator for the Windows attendance agent.
/// 
/// This class intentionally does not contain UI code.
/// UI windows listen to events from this service.
/// 
/// Important rules:
/// - 401 Unauthorized -> ApiClient refreshes once; if refresh fails, SessionExpiredException is thrown.
/// - SessionExpiredException -> force re-login.
/// - 400/403/422 -> business/API error, never queued offline.
/// - Network/server unavailable -> can queue offline and continue locally where safe.
/// </summary>
public sealed class AppStateService : IAppStateService
{
    private readonly IApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly IOfflineQueueService _offlineQueue;
    private readonly IClockService _clock;
    private readonly ISecureTokenStore _tokenStore;
    private readonly ILogger<AppStateService> _logger;
    private readonly AttendanceOptions _attendanceOptions;
    private LocalSessionEntity? _startupRecoverySession;

    private readonly SemaphoreSlim _gate = new(1, 1);

    public AppStateService(
    IApiClient apiClient,
    ISessionService sessionService,
    IOfflineQueueService offlineQueue,
    IClockService clock,
    ISecureTokenStore tokenStore,
    AttendanceOptions attendanceOptions,
    ILogger<AppStateService> logger)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _offlineQueue = offlineQueue;
        _clock = clock;
        _tokenStore = tokenStore;
        _attendanceOptions = attendanceOptions;
        _logger = logger;
    }

    public AppState CurrentState { get; private set; } = AppState.Starting;

    public bool IsWorking => CurrentState == AppState.Working;

    public bool IsIdleLocked => CurrentState == AppState.IdleLocked;

    public bool IsLoggedOut => CurrentState == AppState.LoggedOut;

    public bool IsOnBreak => CurrentState == AppState.OnBreak;

    public event EventHandler<AppStateChangedEventArgs>? StateChanged;

    public event EventHandler? LoginRequested;

    public event EventHandler? LockRequested;

    public event EventHandler? UnlockRequested;

    public event EventHandler? ResumeReasonRequested;

    public event EventHandler<AutoCheckoutWarningEventArgs>? AutoCheckoutWarningRequested;

    public event EventHandler<string>? ForceLoginRequested;

    public event EventHandler<string>? CriticalMessageRequested;

    public async Task InitializeAsync(
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            _logger.LogInformation("Initializing app state.");

            _startupRecoverySession = null;

            /*
             * Startup rule:
             * Always lock the screen and ask login.
             *
             * But before showing login, remember the previous unfinished session
             * so we can recover it after the same employee authenticates.
             */

            var resumeSession = await _sessionService
                .LoadSessionRequiringResumeAsync(ct);

            if (resumeSession is not null)
            {
                _startupRecoverySession = resumeSession;

                TransitionTo(AppState.LoggedOut);

                _logger.LogWarning(
                    "Startup recovery found session requiring resume. SessionId={SessionId}, Employee={Employee}, Status={Status}",
                    resumeSession.Id,
                    resumeSession.EmployeeName,
                    resumeSession.Status);

                LoginRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            var activeSession = await _sessionService
                .LoadActiveSessionAsync(ct);

            if (activeSession is not null)
            {
                _startupRecoverySession = activeSession;

                TransitionTo(AppState.LoggedOut);

                _logger.LogWarning(
                    "Startup recovery found active local session. SessionId={SessionId}, Employee={Employee}, Status={Status}",
                    activeSession.Id,
                    activeSession.EmployeeName,
                    activeSession.Status);

                LoginRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            _sessionService.ClearCurrentSession();
            _tokenStore.ClearAllTokens();

            TransitionTo(AppState.LoggedOut);

            LoginRequested?.Invoke(this, EventArgs.Empty);

            _logger.LogInformation(
                "No unfinished local session found. Login screen requested.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "App state initialization failed.");

            TransitionTo(AppState.Error);

            CriticalMessageRequested?.Invoke(
                this,
                "Attendance agent failed to initialize. Please contact IT.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnLoginSucceededAsync(
    PinLoginResponse loginResponse,
    bool isOfflineSession = false,
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (_startupRecoverySession is not null)
            {
                await RecoverStartupSessionAfterLoginAsync(
                    loginResponse,
                    ct);

                return;
            }

            await StartFreshSessionAfterLoginAsync(
                loginResponse,
                isOfflineSession,
                ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnIdleThresholdReachedAsync(
        CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.Working)
                return;

            var idleStartUtc = _clock.UtcNow;

            _logger.LogInformation(
                "Idle threshold reached. IdleStartUtc={IdleStartUtc}",
                _clock.ToUtcIso(idleStartUtc));

            await _sessionService.MarkIdleStartedAsync(
                idleStartUtc,
                ct);

            TransitionTo(AppState.IdleLocked);

            LockRequested?.Invoke(this, EventArgs.Empty);

            try
            {
                await _apiClient.SendIdleStartAsync(
                    idleStartUtc,
                    ct);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_START failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_START rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Idle start rejected by server. Please login again.",
                    ct);
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_START could not reach backend. Queueing offline.");

                await _offlineQueue.QueueIdleStartAsync(
                    idleStartUtc,
                    ct);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnAutoCheckoutWarningAcknowledgedAsync(
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.IdleLocked)
            {
                _logger.LogWarning(
                    "Auto-checkout warning acknowledgement ignored because current state is {State}.",
                    CurrentState);

                return;
            }

            /*
             * User clicked OK on warning.
             * This means user is back before auto-checkout completed.
             *
             * We move to ResumePending so IdleMonitorWorker stops auto-checkout countdown,
             * but we do NOT unlock the screen yet.
             * Screen unlock happens only after idle-end succeeds.
             */
            TransitionTo(AppState.ResumePending);

            await _sessionService.UpdateStatusAsync(
                nameof(AppState.ResumePending),
                ct);

            _logger.LogInformation(
                "Auto-checkout warning acknowledged. State moved to ResumePending.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnUserReturnedAsync(
    IdleReason reason,
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState == AppState.AutoCheckedOut ||
                CurrentState == AppState.CheckedOut ||
                CurrentState == AppState.LoggedOut)
            {
                _logger.LogWarning(
                    "Idle resume ignored because user is already checked out/logged out. CurrentState={State}",
                    CurrentState);

                await ForceReloginInternalAsync(
                    "You were already auto checked-out. Please login again.",
                    ct);

                return;
            }

            if (CurrentState != AppState.IdleLocked &&
     CurrentState != AppState.ResumePending)
            {
                _logger.LogWarning(
                    "Idle resume ignored because current state is {State}.",
                    CurrentState);

                return;
            }

            if (CurrentState == AppState.IdleLocked)
            {
                /*
                 * User submitted reason without clicking warning OK first.
                 * Move to ResumePending now to block auto-checkout.
                 */
                TransitionTo(AppState.ResumePending);

                await _sessionService.UpdateStatusAsync(
                    nameof(AppState.ResumePending),
                    ct);
            }

            var returnTimeUtc = _clock.UtcNow;

            _logger.LogInformation(
                "User returned from idle. Reason={Reason}, ReturnTimeUtc={ReturnTimeUtc}",
                reason,
                _clock.ToUtcIso(returnTimeUtc));

            try
            {
                await _apiClient.SendIdleEndAsync(
                    returnTimeUtc,
                    reason,
                    ct);

                await _sessionService.ClearIdleAsync(ct);

                TransitionTo(AppState.Working);

                UnlockRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_END failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_END rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Idle-end rejected by server. Please login again.",
                    ct);
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "IDLE_END could not reach backend. Queueing offline and continuing locally.");

                await _offlineQueue.QueueIdleEndAsync(
                    returnTimeUtc,
                    reason,
                    ct);

                await _sessionService.ClearIdleAsync(ct);

                TransitionTo(AppState.Working);

                UnlockRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnAutoCheckoutAsync(
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.IdleLocked)
            {
                _logger.LogInformation(
                    "Auto-checkout skipped because current state is {State}.",
                    CurrentState);

                return;
            }

            /*
             * Very important:
             * Claim the state immediately.
             * This prevents resume/idle-end from running at the same time.
             */
            TransitionTo(AppState.AutoCheckedOut);

            var checkoutTimeUtc = _clock.UtcNow;

            _logger.LogWarning(
                "Auto-checkout triggered. CheckoutTimeUtc={CheckoutTimeUtc}",
                _clock.ToUtcIso(checkoutTimeUtc));

            try
            {
                await _apiClient.SendAutoCheckoutAsync(
                    checkoutTimeUtc,
                    ct);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "AUTO_CHECKOUT failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired during auto-checkout. Please login again.",
                    ct);

                return;
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "AUTO_CHECKOUT rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Auto-checkout rejected by server. Please login again.",
                    ct);

                return;
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "AUTO_CHECKOUT could not reach backend. Queueing offline.");

                await _offlineQueue.QueueAutoCheckoutAsync(
                    checkoutTimeUtc,
                    ct);
            }

            await _sessionService.MarkAutoCheckedOutAsync(
                checkoutTimeUtc,
                ct);

            _logger.LogWarning(
                "Auto-checkout completed. User must login again.");

            await ForceReloginInternalAsync(
                "You were auto checked-out due to inactivity. Please login again.",
                ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnResumeRequestedAsync(
        IdleReason reason,
        CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.AutoCheckedOut)
                return;

            var resumeTimeUtc = _clock.UtcNow;

            _logger.LogInformation(
                "Resume requested. Reason={Reason}, ResumeTimeUtc={ResumeTimeUtc}",
                reason,
                _clock.ToUtcIso(resumeTimeUtc));

            try
            {
                var response = await _apiClient.SendResumeAsync(
                    resumeTimeUtc,
                    reason,
                    ct);

                if (!response.CanResume)
                {
                    _logger.LogWarning(
                        "Backend denied resume. Message={Message}",
                        response.Message);

                    await _sessionService.MarkCheckedOutAsync(
                        resumeTimeUtc,
                        ct);

                    TransitionTo(AppState.CheckedOut);

                    await ForceReloginInternalAsync(
                        response.Message ?? "Your previous session cannot be resumed. Please login again.",
                        ct);

                    return;
                }

                await _sessionService.ClearResumeRequiredAsync(ct);

                TransitionTo(AppState.Working);

                UnlockRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "RESUME failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);
            }
            catch (ApiRequestException ex) when ((int)ex.StatusCode == 422)
            {
                _logger.LogWarning(
                    ex,
                    "RESUME rejected with 422. Local resume state is stale. Body={Body}",
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Resume state is stale. Please login again.",
                    ct);

                return;
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "RESUME rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Resume rejected by server. Please login again.",
                    ct);
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "RESUME could not reach backend.");

                CriticalMessageRequested?.Invoke(
                    this,
                    "Server is not reachable. Please connect to the network and try resume again.");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnManualCheckoutAsync(
        CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState is AppState.LoggedOut or AppState.CheckedOut)
                return;

            var checkoutTimeUtc = _clock.UtcNow;

            _logger.LogInformation(
                "Manual checkout requested. CheckoutTimeUtc={CheckoutTimeUtc}",
                _clock.ToUtcIso(checkoutTimeUtc));

            try
            {
                await _apiClient.SendAttendanceEventAsync(
                    AttendanceEventType.CHECK_OUT,
                    checkoutTimeUtc,
                    notes: "Manual checkout from Windows app",
                    ct);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "CHECK_OUT failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);

                return;
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "CHECK_OUT rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Checkout rejected by server. Please login again.",
                    ct);

                return;
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "CHECK_OUT could not reach backend. Queueing offline.");

                await _offlineQueue.QueueAttendanceEventAsync(
                    AttendanceEventType.CHECK_OUT,
                    checkoutTimeUtc,
                    notes: "Queued manual checkout",
                    ct);
            }

            await _sessionService.MarkCheckedOutAsync(
                checkoutTimeUtc,
                ct);

            TransitionTo(AppState.CheckedOut);

            await ForceReloginInternalAsync(
                "Checked out successfully.",
                ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ForceReloginAsync(
        string reason,
        CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            await ForceReloginInternalAsync(
                reason,
                ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task ForceReloginInternalAsync(
    string reason,
    CancellationToken ct)
    {
        _logger.LogWarning(
            "Force re-login requested. Reason={Reason}",
            reason);

        _sessionService.ClearCurrentSession();

        /*
         * Forced re-login means current auth state is no longer trusted.
         * Clear both access token and refresh token.
         */
        _tokenStore.ClearAllTokens();

        TransitionTo(AppState.LoggedOut);

        /*
         * One dedicated event for the UI.
         * App.xaml.cs will use this to hide warning, idle, resume,
         * and then show login.
         */
        ForceLoginRequested?.Invoke(
            this,
            reason);

        return Task.CompletedTask;
    }

    private void TransitionTo(AppState newState)
    {
        if (CurrentState == newState)
            return;

        var oldState = CurrentState;
        CurrentState = newState;

        _logger.LogInformation(
            "State changed: {OldState} -> {NewState}",
            oldState,
            newState);

        StateChanged?.Invoke(
            this,
            new AppStateChangedEventArgs(
                oldState,
                newState));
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

    public Task OnAutoCheckoutWarningAsync(
    TimeSpan remainingTime,
    CancellationToken ct = default)
    {
        if (CurrentState != AppState.IdleLocked)
            return Task.CompletedTask;

        _logger.LogWarning(
            "Auto-checkout warning requested. RemainingMinutes={RemainingMinutes}, RemainingSeconds={RemainingSeconds}",
            Math.Max(0, (int)Math.Ceiling(remainingTime.TotalMinutes)),
            Math.Max(0, (int)Math.Ceiling(remainingTime.TotalSeconds)));

        AutoCheckoutWarningRequested?.Invoke(
            this,
            new AutoCheckoutWarningEventArgs(
                remainingTime));

        return Task.CompletedTask;
    }

    public async Task OnBreakStartAsync(
    CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.Working)
            {
                _logger.LogWarning(
                    "Break start ignored because current state is {State}.",
                    CurrentState);

                return;
            }

            var breakStartTimeUtc = _clock.UtcNow;

            _logger.LogInformation(
                "Manual break started. BreakStartTimeUtc={BreakStartTimeUtc}",
                _clock.ToUtcIso(breakStartTimeUtc));

            try
            {
                await _apiClient.SendAttendanceEventAsync(
                    AttendanceEventType.BREAK_START,
                    breakStartTimeUtc,
                    notes: "Manual break started from Windows app",
                    ct);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_START failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);

                return;
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_START rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Break start was rejected by server. Please login again.",
                    ct);

                return;
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_START could not reach backend. Queueing offline.");

                await _offlineQueue.QueueAttendanceEventAsync(
                    AttendanceEventType.BREAK_START,
                    breakStartTimeUtc,
                    notes: "Queued manual break start",
                    ct);
            }

            await _sessionService.UpdateStatusAsync(
                nameof(AppState.OnBreak),
                ct);

            TransitionTo(AppState.OnBreak);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task OnBreakEndAsync(
        CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);

        try
        {
            if (CurrentState != AppState.OnBreak)
            {
                _logger.LogWarning(
                    "Break end ignored because current state is {State}.",
                    CurrentState);

                return;
            }

            var breakEndTimeUtc = _clock.UtcNow;

            _logger.LogInformation(
                "Manual break ended. BreakEndTimeUtc={BreakEndTimeUtc}",
                _clock.ToUtcIso(breakEndTimeUtc));

            try
            {
                await _apiClient.SendAttendanceEventAsync(
                    AttendanceEventType.BREAK_END,
                    breakEndTimeUtc,
                    notes: "Manual break ended from Windows app",
                    ct);
            }
            catch (SessionExpiredException ex)
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_END failed because session expired.");

                await ForceReloginInternalAsync(
                    "Session expired. Please login again.",
                    ct);

                return;
            }
            catch (ApiRequestException ex) when (ex.IsBusinessError)
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_END rejected by backend. Status={Status}, Body={Body}",
                    (int)ex.StatusCode,
                    ex.ResponseBody);

                await ForceReloginInternalAsync(
                    "Break end was rejected by server. Please login again.",
                    ct);

                return;
            }
            catch (Exception ex) when (IsNetworkLikeFailure(ex))
            {
                _logger.LogWarning(
                    ex,
                    "BREAK_END could not reach backend. Queueing offline.");

                await _offlineQueue.QueueAttendanceEventAsync(
                    AttendanceEventType.BREAK_END,
                    breakEndTimeUtc,
                    notes: "Queued manual break end",
                    ct);
            }

            await _sessionService.UpdateStatusAsync(
                nameof(AppState.Working),
                ct);

            TransitionTo(AppState.Working);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartFreshSessionAfterLoginAsync(
    PinLoginResponse loginResponse,
    bool isOfflineSession,
    CancellationToken ct)
    {
        _logger.LogInformation(
            "Fresh login detected. Creating new local session and sending CHECK_IN.");

        await _sessionService.CreateSessionAfterLoginAsync(
            loginResponse,
            isOfflineSession,
            ct);

        var checkInTimeUtc = _clock.UtcNow;

        try
        {
            await _apiClient.SendAttendanceEventAsync(
                AttendanceEventType.CHECK_IN,
                checkInTimeUtc,
                notes: "Windows app login",
                ct);
        }
        catch (SessionExpiredException ex)
        {
            _logger.LogWarning(
                ex,
                "CHECK_IN failed because session expired immediately after login.");

            await ForceReloginInternalAsync(
                "Session expired. Please login again.",
                ct);

            return;
        }
        catch (ApiRequestException ex) when (ex.IsBusinessError)
        {
            _logger.LogWarning(
                ex,
                "CHECK_IN rejected by backend. Status={Status}, Body={Body}",
                (int)ex.StatusCode,
                ex.ResponseBody);

            await ForceReloginInternalAsync(
                "Login was accepted, but check-in was rejected by server. Please login again.",
                ct);

            return;
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "CHECK_IN could not reach backend. Queueing offline CHECK_IN.");

            await _offlineQueue.QueueAttendanceEventAsync(
                AttendanceEventType.CHECK_IN,
                checkInTimeUtc,
                notes: "Queued CHECK_IN after Windows app login",
                ct);
        }

        TransitionTo(AppState.Working);

        _logger.LogInformation(
            "Fresh login completed. Unlock requested.");

        UnlockRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task RecoverStartupSessionAfterLoginAsync(
    PinLoginResponse loginResponse,
    CancellationToken ct)
    {
        var session = _startupRecoverySession;

        if (session is null)
            return;

        if (!IsSameEmployee(session, loginResponse))
        {
            await AutoCloseLocalPreviousSessionAndStartFreshAsync(
                session,
                loginResponse,
                ct);

            return;
        }

        _logger.LogInformation(
            "Startup recovery login accepted. SessionId={SessionId}, Status={Status}",
            session.Id,
            session.Status);

        /*
         * Important:
         * Load the existing session into SessionService.CurrentSession.
         * LoadActiveSessionAsync / LoadSessionRequiringResumeAsync already did this during InitializeAsync.
         * So we do not create a new local session and we do not send duplicate CHECK_IN.
         */

        if (session.RequiresResumeReason ||
            string.Equals(session.Status, nameof(AppState.AutoCheckedOut), StringComparison.OrdinalIgnoreCase))
        {
            TransitionTo(AppState.AutoCheckedOut);

            _startupRecoverySession = null;

            ResumeReasonRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (string.Equals(session.Status, nameof(AppState.IdleLocked), StringComparison.OrdinalIgnoreCase))
        {
            await RecoverIdleLockedSessionAsync(
                session,
                ct);

            _startupRecoverySession = null;
            return;
        }

        if (string.Equals(session.Status, nameof(AppState.OnBreak), StringComparison.OrdinalIgnoreCase))
        {
            TransitionTo(AppState.OnBreak);

            _startupRecoverySession = null;

            /*
             * For now, manual break does not lock the screens after login.
             * When we add full-screen break lock, this will change.
             */
            UnlockRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (string.Equals(session.Status, nameof(AppState.Working), StringComparison.OrdinalIgnoreCase))
        {
            await TrySendRecoveryHeartbeatAsync(ct);

            TransitionTo(AppState.Working);

            _startupRecoverySession = null;

            UnlockRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        _logger.LogWarning(
            "Startup recovery found unsupported status. Status={Status}. Starting fresh login.",
            session.Status);

        _startupRecoverySession = null;

        await StartFreshSessionAfterLoginAsync(
            loginResponse,
            isOfflineSession: false,
            ct);
    }

    private async Task RecoverIdleLockedSessionAsync(
    LocalSessionEntity session,
    CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(session.CurrentIdleStartUtc) ||
            !DateTimeOffset.TryParse(session.CurrentIdleStartUtc, out var idleStartUtc))
        {
            _logger.LogWarning(
                "Recovered IdleLocked session has no valid idle start time. SessionId={SessionId}",
                session.Id);

            TransitionTo(AppState.IdleLocked);

            LockRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        var idleDuration = _clock.UtcNow.ToUniversalTime() - idleStartUtc.ToUniversalTime();

        var autoCheckoutAfter = TimeSpan.FromMinutes(
            _attendanceOptions.AutoCheckoutMinutes);

        if (idleDuration >= autoCheckoutAfter)
        {
            _logger.LogWarning(
                "Recovered IdleLocked session already crossed auto-checkout threshold. IdleMinutes={IdleMinutes}",
                (int)idleDuration.TotalMinutes);

            await CompleteRecoveredAutoCheckoutAsync(
                _clock.UtcNow,
                ct);

            return;
        }

        _logger.LogInformation(
            "Recovered IdleLocked session still within auto-checkout limit. IdleSeconds={IdleSeconds}",
            (int)idleDuration.TotalSeconds);

        TransitionTo(AppState.IdleLocked);

        LockRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task CompleteRecoveredAutoCheckoutAsync(
    DateTimeOffset checkoutTimeUtc,
    CancellationToken ct)
    {
        try
        {
            await _apiClient.SendAutoCheckoutAsync(
                checkoutTimeUtc,
                ct);
        }
        catch (SessionExpiredException ex)
        {
            _logger.LogWarning(
                ex,
                "Recovered AUTO_CHECKOUT failed because session expired.");

            await ForceReloginInternalAsync(
                "Session expired during recovery. Please login again.",
                ct);

            return;
        }
        catch (ApiRequestException ex) when (ex.IsBusinessError)
        {
            _logger.LogWarning(
                ex,
                "Recovered AUTO_CHECKOUT rejected by backend. Status={Status}, Body={Body}",
                (int)ex.StatusCode,
                ex.ResponseBody);

            await ForceReloginInternalAsync(
                "Auto-checkout recovery was rejected by server. Please login again.",
                ct);

            return;
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Recovered AUTO_CHECKOUT could not reach backend. Queueing offline.");

            await _offlineQueue.QueueAutoCheckoutAsync(
                checkoutTimeUtc,
                ct);
        }

        await _sessionService.MarkAutoCheckedOutAsync(
            checkoutTimeUtc,
            ct);

        TransitionTo(AppState.AutoCheckedOut);

        ResumeReasonRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task TrySendRecoveryHeartbeatAsync(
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

            _logger.LogInformation(
                "Recovery heartbeat sent successfully.");
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Recovery heartbeat failed due to network/server issue. Continuing locally.");
        }
    }

    private static bool IsSameEmployee(
    LocalSessionEntity session,
    PinLoginResponse loginResponse)
    {
        if (session.EmployeeId != Guid.Empty &&
            loginResponse.EmployeeId != Guid.Empty &&
            session.EmployeeId == loginResponse.EmployeeId)
        {
            return true;
        }

        return string.Equals(
            session.Email?.Trim(),
            loginResponse.Email?.Trim(),
            StringComparison.OrdinalIgnoreCase);
    }


    private async Task AutoCloseLocalPreviousSessionAndStartFreshAsync(
    LocalSessionEntity previousSession,
    PinLoginResponse newLoginResponse,
    CancellationToken ct)
    {
        var localCheckoutTimeUtc = GetBestLocalCheckoutTimeUtc(
            previousSession);

        _logger.LogWarning(
            "Different employee logged in during startup recovery. Backend PIN login has already handled previous machine session. Closing old local session only. PreviousSessionId={PreviousSessionId}, PreviousEmployee={PreviousEmployee}, PreviousEmail={PreviousEmail}, NewEmployee={NewEmployee}, NewEmail={NewEmail}, LocalCheckoutTimeUtc={LocalCheckoutTimeUtc}",
            previousSession.Id,
            previousSession.EmployeeName,
            previousSession.Email,
            newLoginResponse.FullName,
            newLoginResponse.Email,
            _clock.ToUtcIso(localCheckoutTimeUtc));

        /*
         * Do not call backend auto-checkout here.
         * Backend already handled previous employee during PIN login
         * using machineIdentifier.
         *
         * Here we only clean local SQLite state.
         */
        await _sessionService.MarkSpecificSessionCheckedOutAsync(
            previousSession.Id,
            localCheckoutTimeUtc,
            ct);

        _startupRecoverySession = null;

        await StartFreshSessionAfterLoginAsync(
            newLoginResponse,
            isOfflineSession: false,
            ct);
    }

    private DateTimeOffset GetBestLocalCheckoutTimeUtc(
    LocalSessionEntity previousSession)
    {
        /*
         * This is only for local SQLite cleanup.
         * Backend decides the official checkout time.
         *
         * Priority:
         * 1. Last heartbeat time
         * 2. Current idle start time
         * 3. Check-in time
         * 4. Current UTC time fallback
         */

        if (!string.IsNullOrWhiteSpace(previousSession.LastHeartbeatTimeUtc) &&
            DateTimeOffset.TryParse(previousSession.LastHeartbeatTimeUtc, out var lastHeartbeat))
        {
            return lastHeartbeat.ToUniversalTime();
        }

        if (!string.IsNullOrWhiteSpace(previousSession.CurrentIdleStartUtc) &&
            DateTimeOffset.TryParse(previousSession.CurrentIdleStartUtc, out var idleStart))
        {
            return idleStart.ToUniversalTime();
        }

        if (!string.IsNullOrWhiteSpace(previousSession.CheckInTimeUtc) &&
            DateTimeOffset.TryParse(previousSession.CheckInTimeUtc, out var checkIn))
        {
            return checkIn.ToUniversalTime();
        }

        return _clock.UtcNow;
    }
}
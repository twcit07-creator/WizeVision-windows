using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Data;
using WizeVision.Attendance.Agent.Data.Entities;
using WizeVision.Attendance.Agent.Machine;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Manages the current local employee session.
/// 
/// Important:
/// - This class does not manage JWT/refresh tokens.
/// - Tokens are handled only by ISecureTokenStore.
/// - All stored timestamps are UTC ISO-8601 strings.
/// </summary>
public sealed class SessionService : ISessionService
{
    private readonly IAppRepository _repository;
    private readonly IMachineIdentityService _machineIdentity;
    private readonly IClockService _clock;
    private readonly ILogger<SessionService> _logger;

    public SessionService(
        IAppRepository repository,
        IMachineIdentityService machineIdentity,
        IClockService clock,
        ILogger<SessionService> logger)
    {
        _repository = repository;
        _machineIdentity = machineIdentity;
        _clock = clock;
        _logger = logger;
    }

    public LocalSessionEntity? CurrentSession { get; private set; }

    public bool HasActiveSession =>
        CurrentSession is not null &&
        (
            CurrentSession.Status == nameof(AppState.Working) ||
            CurrentSession.Status == nameof(AppState.OnBreak) ||
            CurrentSession.Status == nameof(AppState.IdleLocked) ||
            CurrentSession.Status == nameof(AppState.AutoCheckedOut)
        );

    public async Task<LocalSessionEntity> CreateSessionAfterLoginAsync(
        PinLoginResponse loginResponse,
        bool isOfflineSession,
        CancellationToken ct = default)
    {
        if (loginResponse.EmployeeId == Guid.Empty)
            throw new InvalidOperationException("Login response employeeId is empty.");

        if (string.IsNullOrWhiteSpace(loginResponse.Email))
            throw new InvalidOperationException("Login response email is missing.");

        var now = _clock.UtcNow;

        var session = new LocalSessionEntity
        {
            Id = Guid.NewGuid(),
            EmployeeId = loginResponse.EmployeeId,
            EmployeeCode = loginResponse.EmployeeCode ?? string.Empty,
            EmployeeName = loginResponse.FullName ?? loginResponse.Email ?? "Unknown Employee",
            Email = loginResponse.Email,
            Role = loginResponse.Role,
            Department = loginResponse.Department,
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            Status = nameof(AppState.Working),
            CheckInTimeUtc = _clock.ToUtcIso(now),
            CheckOutTimeUtc = null,
            LastHeartbeatTimeUtc = null,
            CurrentIdleStartUtc = null,
            IsOfflineSession = isOfflineSession,
            RequiresResumeReason = false,
            CreatedAtUtc = _clock.ToUtcIso(now),
            UpdatedAtUtc = _clock.ToUtcIso(now)
        };

        await _repository.AddSessionAsync(
            session,
            ct);

        CurrentSession = session;

        _logger.LogInformation(
            "Local session created. Employee={Employee}, Email={Email}, Offline={Offline}, SessionId={SessionId}",
            session.EmployeeName,
            session.Email,
            isOfflineSession,
            session.Id);

        return session;
    }

    public async Task<LocalSessionEntity?> LoadActiveSessionAsync(
        CancellationToken ct = default)
    {
        var session = await _repository.GetActiveSessionAsync(ct);

        CurrentSession = session;

        if (session is null)
        {
            _logger.LogInformation("No active local session found.");
            return null;
        }

        _logger.LogInformation(
            "Active local session loaded. Employee={Employee}, Status={Status}, SessionId={SessionId}",
            session.EmployeeName,
            session.Status,
            session.Id);

        return session;
    }

    public async Task<LocalSessionEntity?> LoadSessionRequiringResumeAsync(
        CancellationToken ct = default)
    {
        var session = await _repository.GetSessionRequiringResumeAsync(ct);

        if (session is null)
        {
            _logger.LogInformation("No local session requiring resume found.");
            return null;
        }

        CurrentSession = session;

        _logger.LogInformation(
            "Local session requiring resume loaded. Employee={Employee}, SessionId={SessionId}",
            session.EmployeeName,
            session.Id);

        return session;
    }

    public async Task UpdateStatusAsync(
        string status,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(status))
            throw new ArgumentException("Status cannot be empty.", nameof(status));

        var session = EnsureCurrentSession();

        session.Status = status;
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.UpdateSessionAsync(
            session,
            ct);

        _logger.LogInformation(
            "Local session status updated. SessionId={SessionId}, Status={Status}",
            session.Id,
            status);
    }

    public async Task UpdateLastHeartbeatAsync(
        DateTimeOffset heartbeatTimeUtc,
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        session.LastHeartbeatTimeUtc = _clock.ToUtcIso(
            heartbeatTimeUtc.ToUniversalTime());

        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.UpdateSessionAsync(
            session,
            ct);
    }

    public async Task MarkIdleStartedAsync(
        DateTimeOffset idleStartUtc,
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        var normalizedIdleStart = idleStartUtc.ToUniversalTime();

        session.Status = nameof(AppState.IdleLocked);
        session.CurrentIdleStartUtc = _clock.ToUtcIso(normalizedIdleStart);
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.UpdateSessionAsync(
            session,
            ct);

        var idleEvent = new IdleEventEntity
        {
            Id = Guid.NewGuid(),
            LocalSessionId = session.Id,
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            IdleStartTimeUtc = _clock.ToUtcIso(normalizedIdleStart),
            ReturnTimeUtc = null,
            Reason = null,
            DurationSeconds = null,
            EndedByAutoCheckout = false,
            IdleStartSynced = false,
            IdleEndSynced = false,
            CreatedAtUtc = _clock.ToUtcIso(_clock.UtcNow),
            UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow)
        };

        await _repository.AddIdleEventAsync(
            idleEvent,
            ct);

        _logger.LogInformation(
            "Local idle started. SessionId={SessionId}, IdleStartUtc={IdleStartUtc}",
            session.Id,
            idleEvent.IdleStartTimeUtc);
    }

    public async Task ClearIdleAsync(
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        session.Status = nameof(AppState.Working);
        session.CurrentIdleStartUtc = null;
        session.RequiresResumeReason = false;
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.UpdateSessionAsync(
            session,
            ct);

        _logger.LogInformation(
            "Local idle state cleared. SessionId={SessionId}",
            session.Id);
    }

    public async Task MarkAutoCheckedOutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        var normalizedCheckout = checkoutTimeUtc.ToUniversalTime();

        session.Status = nameof(AppState.AutoCheckedOut);
        session.CheckOutTimeUtc = _clock.ToUtcIso(normalizedCheckout);
        session.RequiresResumeReason = true;
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.UpdateSessionAsync(
            session,
            ct);

        await _repository.MarkOpenIdleEventAutoCheckedOutAsync(
            session.Id,
            normalizedCheckout,
            ct);

        _logger.LogWarning(
            "Local session auto-checked-out. SessionId={SessionId}, CheckoutTimeUtc={CheckoutTimeUtc}",
            session.Id,
            session.CheckOutTimeUtc);
    }

    public async Task ClearResumeRequiredAsync(
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        session.RequiresResumeReason = false;
        session.CurrentIdleStartUtc = null;
        session.Status = nameof(AppState.Working);
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.ClearResumeRequiredAsync(
            session.Id,
            ct);

        CurrentSession = session;

        _logger.LogInformation(
            "Local resume-required state cleared. SessionId={SessionId}",
            session.Id);
    }

    public async Task MarkCheckedOutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default)
    {
        var session = EnsureCurrentSession();

        var normalizedCheckout = checkoutTimeUtc.ToUniversalTime();

        session.Status = nameof(AppState.CheckedOut);
        session.CheckOutTimeUtc = _clock.ToUtcIso(normalizedCheckout);
        session.CurrentIdleStartUtc = null;
        session.RequiresResumeReason = false;
        session.UpdatedAtUtc = _clock.ToUtcIso(_clock.UtcNow);

        await _repository.MarkSessionCheckedOutAsync(
            session.Id,
            normalizedCheckout,
            ct);

        _logger.LogInformation(
            "Local session checked out. SessionId={SessionId}, CheckoutTimeUtc={CheckoutTimeUtc}",
            session.Id,
            session.CheckOutTimeUtc);

        ClearCurrentSession();
    }

    public void ClearCurrentSession()
    {
        if (CurrentSession is not null)
        {
            _logger.LogInformation(
                "Current in-memory session cleared. SessionId={SessionId}",
                CurrentSession.Id);
        }

        CurrentSession = null;
    }

    private LocalSessionEntity EnsureCurrentSession()
    {
        if (CurrentSession is null)
            throw new LocalStateException("No active local session is loaded.");

        return CurrentSession;
    }

    public async Task MarkSpecificSessionCheckedOutAsync(
    Guid localSessionId,
    DateTimeOffset checkoutTimeUtc,
    CancellationToken ct = default)
    {
        if (localSessionId == Guid.Empty)
            return;

        /*
         * If there was an open idle event for this session,
         * close it locally using the same checkout time.
         */
        await _repository.MarkOpenIdleEventAutoCheckedOutAsync(
            localSessionId,
            checkoutTimeUtc,
            ct);

        await _repository.MarkSessionCheckedOutAsync(
            localSessionId,
            checkoutTimeUtc,
            ct);

        if (CurrentSession is not null &&
            CurrentSession.Id == localSessionId)
        {
            ClearCurrentSession();
        }
    }
}
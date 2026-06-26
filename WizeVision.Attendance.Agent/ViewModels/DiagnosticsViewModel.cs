using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Machine;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// ViewModel for production diagnostics/log window.
/// 
/// Important:
/// - This window is safe for production.
/// - It never shows JWT, refresh token, PIN, or Authorization header.
/// - It shows useful IT/support information.
/// </summary>
public sealed partial class DiagnosticsViewModel : ViewModelBase
{
    private readonly IAppStateService _appStateService;
    private readonly ISessionService _sessionService;
    private readonly IOfflineQueueService _offlineQueueService;
    private readonly ILogBufferService _logBufferService;
    private readonly IMachineIdentityService _machineIdentityService;
    private readonly ApiOptions _apiOptions;
    private readonly IClockService _clock;
    private readonly ILogger<DiagnosticsViewModel> _logger;

    [ObservableProperty]
    private string _appState = "Unknown";

    [ObservableProperty]
    private string _employeeName = "-";

    [ObservableProperty]
    private string _employeeEmail = "-";

    [ObservableProperty]
    private string _machineIdentifier = "-";

    [ObservableProperty]
    private string _machineName = "-";

    [ObservableProperty]
    private string _apiBaseUrl = "-";

    [ObservableProperty]
    private string _lastHeartbeat = "-";

    [ObservableProperty]
    private int _pendingOfflineCount;

    [ObservableProperty]
    private string _lastRefreshedAt = "-";

    public DiagnosticsViewModel(
        IAppStateService appStateService,
        ISessionService sessionService,
        IOfflineQueueService offlineQueueService,
        ILogBufferService logBufferService,
        IMachineIdentityService machineIdentityService,
        ApiOptions apiOptions,
        IClockService clock,
        ILogger<DiagnosticsViewModel> logger)
    {
        _appStateService = appStateService;
        _sessionService = sessionService;
        _offlineQueueService = offlineQueueService;
        _logBufferService = logBufferService;
        _machineIdentityService = machineIdentityService;
        _apiOptions = apiOptions;
        _clock = clock;
        _logger = logger;

        MachineIdentifier = _machineIdentityService.MachineIdentifier;
        MachineName = _machineIdentityService.MachineName;
        ApiBaseUrl = _apiOptions.BaseUrl;

        LogLines = [];
    }

    public ObservableCollection<string> LogLines { get; }

    public async Task RefreshAsync(
        CancellationToken ct = default)
    {
        try
        {
            AppState = _appStateService.CurrentState.ToString();

            var session = _sessionService.CurrentSession;

            if (session is not null)
            {
                EmployeeName = string.IsNullOrWhiteSpace(session.EmployeeName)
                    ? "-"
                    : session.EmployeeName;

                EmployeeEmail = string.IsNullOrWhiteSpace(session.Email)
                    ? "-"
                    : session.Email;

                LastHeartbeat = TryFormatUtc(session.LastHeartbeatTimeUtc);
            }
            else
            {
                EmployeeName = "-";
                EmployeeEmail = "-";
                LastHeartbeat = "-";
            }

            PendingOfflineCount = await _offlineQueueService
                .GetPendingCountAsync(ct);

            LastRefreshedAt = _clock.FormatCompanyDateTime(
                _clock.UtcNow);

            var latestLines = _logBufferService.GetLatestLines();

            LogLines.Clear();

            foreach (var line in latestLines)
            {
                LogLines.Add(line);
            }

            _logger.LogDebug("Diagnostics window refreshed.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to refresh diagnostics window.");

            SetError("Failed to refresh diagnostics.");
        }
    }

    public void ClearInMemoryLogs()
    {
        _logBufferService.Clear();

        LogLines.Clear();

        _logger.LogInformation(
            "Diagnostics in-memory logs cleared by user.");
    }

    private string TryFormatUtc(string? utcIso)
    {
        if (string.IsNullOrWhiteSpace(utcIso))
            return "-";

        if (!DateTimeOffset.TryParse(utcIso, out var parsed))
            return utcIso;

        return _clock.FormatCompanyDateTime(
            parsed.ToUniversalTime());
    }
}
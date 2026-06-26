using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// Small status ViewModel used for tray/status display.
/// This keeps UI text separated from AppStateService.
/// </summary>
public sealed partial class TrayStatusViewModel : ViewModelBase
{
    private readonly IAppStateService _appStateService;
    private readonly ISessionService _sessionService;
    private readonly IOfflineQueueService _offlineQueueService;
    private readonly IClockService _clock;
    private readonly ILogger<TrayStatusViewModel> _logger;

    [ObservableProperty]
    private string _stateText = "Starting";

    [ObservableProperty]
    private string _employeeText = "-";

    [ObservableProperty]
    private string _lastHeartbeatText = "-";

    [ObservableProperty]
    private string _pendingOfflineText = "0 pending";

    public TrayStatusViewModel(
        IAppStateService appStateService,
        ISessionService sessionService,
        IOfflineQueueService offlineQueueService,
        IClockService clock,
        ILogger<TrayStatusViewModel> logger)
    {
        _appStateService = appStateService;
        _sessionService = sessionService;
        _offlineQueueService = offlineQueueService;
        _clock = clock;
        _logger = logger;

        _appStateService.StateChanged += OnStateChanged;
    }

    public async Task RefreshAsync(
        CancellationToken ct = default)
    {
        try
        {
            StateText = _appStateService.CurrentState.ToString();

            var session = _sessionService.CurrentSession;

            EmployeeText = session is null
                ? "-"
                : $"{session.EmployeeName} ({session.Email})";

            if (!string.IsNullOrWhiteSpace(session?.LastHeartbeatTimeUtc) &&
                DateTimeOffset.TryParse(session.LastHeartbeatTimeUtc, out var heartbeatUtc))
            {
                LastHeartbeatText = _clock.FormatCompanyDateTime(
                    heartbeatUtc.ToUniversalTime());
            }
            else
            {
                LastHeartbeatText = "-";
            }

            var pending = await _offlineQueueService
                .GetPendingCountAsync(ct);

            PendingOfflineText = $"{pending} pending";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to refresh tray status.");

            SetError("Could not refresh status.");
        }
    }

    private async void OnStateChanged(
        object? sender,
        AppStateChangedEventArgs e)
    {
        StateText = e.NewState.ToString();

        await RefreshAsync();
    }
}
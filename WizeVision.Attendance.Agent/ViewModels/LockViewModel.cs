using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// ViewModel for the idle lock window.
/// User must select an idle reason before the app unlocks.
/// </summary>
public sealed partial class LockViewModel : ViewModelBase
{
    private readonly IAppStateService _appStateService;
    private readonly IClockService _clock;
    private readonly ILogger<LockViewModel> _logger;

    [ObservableProperty]
    private string _title = "You are marked as idle";

    [ObservableProperty]
    private string _subtitle = "Please select the reason before continuing.";

    [ObservableProperty]
    private string _idleStartedAtText = string.Empty;

    [ObservableProperty]
    private IdleReasonOption? _selectedReason;

    [ObservableProperty]
    private bool _canCloseWindow;

    public LockViewModel(
        IAppStateService appStateService,
        IClockService clock,
        ILogger<LockViewModel> logger)
    {
        _appStateService = appStateService;
        _clock = clock;
        _logger = logger;

        Reasons =
        [
            new IdleReasonOption(IdleReason.WASHROOM_BREAK, "Washroom Break"),
            new IdleReasonOption(IdleReason.TEA_BREAK, "Tea Break"),
            new IdleReasonOption(IdleReason.LUNCH_BREAK, "Lunch Break"),
            new IdleReasonOption(IdleReason.IN_MEETING, "In Meeting"),
            new IdleReasonOption(IdleReason.PROJECT_DISCUSSION, "Project Discussion")
        ];
    }

    public ObservableCollection<IdleReasonOption> Reasons { get; }

    public void PrepareForIdleLock(
        DateTimeOffset idleStartedUtc)
    {
        ClearMessages();

        CanCloseWindow = false;
        SelectedReason = null;

        Title = "You are marked as idle";
        Subtitle = "Please select the reason before continuing.";
        IdleStartedAtText = $"Idle started at {_clock.FormatCompanyTime(idleStartedUtc)}";
    }

    public async Task<bool> SubmitReasonAsync(
        CancellationToken ct = default)
    {
        if (IsBusy)
            return false;

        ClearMessages();

        if (SelectedReason is null)
        {
            SetError("Please select an idle reason.");
            return false;
        }

        IsBusy = true;
        SetStatus("Recording your return...");

        try
        {
            await _appStateService.OnUserReturnedAsync(
                SelectedReason.Value,
                ct);

            CanCloseWindow = true;
            SetStatus("Return recorded.");

            _logger.LogInformation(
                "Idle reason submitted. Reason={Reason}",
                SelectedReason.Value);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to submit idle reason.");

            SetError("Could not record your return. Please contact IT.");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed class IdleReasonOption
{
    public IdleReasonOption(
        IdleReason value,
        string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public IdleReason Value { get; }

    public string DisplayName { get; }

    public override string ToString()
    {
        return DisplayName;
    }
}
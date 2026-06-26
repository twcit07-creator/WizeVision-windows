using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.ViewModels;

public sealed partial class ResumeViewModel : ViewModelBase
{
    private readonly IAppStateService _appStateService;
    private readonly ILogger<ResumeViewModel> _logger;

    [ObservableProperty]
    private IdleReason _selectedReason;

    [ObservableProperty]
    private bool _canCloseWindow;

    [ObservableProperty]
    private string _title = "Resume attendance";

    [ObservableProperty]
    private string _message = "You were auto checked-out due to inactivity. Please select the reason before continuing.";

    public ResumeViewModel(
        IAppStateService appStateService,
        ILogger<ResumeViewModel> logger)
    {
        _appStateService = appStateService;
        _logger = logger;

        SelectedReason = ReasonOptions[0].Value;
    }

    public IReadOnlyList<ResumeReasonOption> ReasonOptions { get; } =
    [
        new ResumeReasonOption(
            IdleReason.WASHROOM_BREAK,
            "Washroom Break"),

        new ResumeReasonOption(
            IdleReason.TEA_BREAK,
            "Tea Break"),

        new ResumeReasonOption(
            IdleReason.LUNCH_BREAK,
            "Lunch Break"),

        new ResumeReasonOption(
            IdleReason.IN_MEETING,
            "In a Meeting"),

        new ResumeReasonOption(
            IdleReason.PROJECT_DISCUSSION,
            "Project Discussion")
    ];

    public void PrepareForResume()
    {
        ClearMessages();

        CanCloseWindow = false;
        SelectedReason = ReasonOptions[0].Value;
    }

    public async Task<bool> SubmitReasonAsync(CancellationToken ct = default)
    {
        if (IsBusy) return false;

        IsBusy = true;
        ClearMessages();

        try
        {
            // Fix: was OnUserReturnedAsync — wrong for AutoCheckedOut state
            await _appStateService.OnResumeRequestedAsync(SelectedReason, ct);

            CanCloseWindow = true;
            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = "Unable to resume attendance. Please try again or contact admin.";
            _logger.LogError(ex, "Resume reason submission failed.");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task<bool> SubmitResumeReasonAsync(
        CancellationToken ct = default)
    {
        return SubmitReasonAsync(
            ct);
    }
}

public sealed record ResumeReasonOption(
    IdleReason Value,
    string DisplayName);
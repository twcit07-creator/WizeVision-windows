using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// ViewModel for the auto-checkout warning popup.
/// This appears before the final auto-checkout happens.
/// </summary>
public sealed partial class AutoCheckoutWarningViewModel : ViewModelBase
{
    private readonly ILogger<AutoCheckoutWarningViewModel> _logger;

    [ObservableProperty]
    private string _title = "Auto checkout warning";

    [ObservableProperty]
    private string _message = "You will be auto checked-out soon due to inactivity.";

    [ObservableProperty]
    private string _remainingTimeText = string.Empty;

    [ObservableProperty]
    private bool _canCloseWindow;

    public AutoCheckoutWarningViewModel(
        ILogger<AutoCheckoutWarningViewModel> logger)
    {
        _logger = logger;
    }

    public void Prepare(
        TimeSpan remainingTime)
    {
        ClearMessages();

        CanCloseWindow = true;

        var remainingMinutes = Math.Max(
            0,
            (int)Math.Ceiling(remainingTime.TotalMinutes));

        RemainingTimeText = remainingMinutes <= 1
            ? "Less than 1 minute remaining"
            : $"{remainingMinutes} minutes remaining";

        _logger.LogWarning(
            "Auto-checkout warning prepared. RemainingMinutes={RemainingMinutes}",
            remainingMinutes);
    }
}
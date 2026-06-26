using System.ComponentModel;
using System.Windows;
using WizeVision.Attendance.Agent.Services;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class AutoCheckoutWarningWindow : Window
{
    private readonly AutoCheckoutWarningViewModel _viewModel;
    private readonly IAppStateService _appStateService;

    private bool _allowClose;

    public AutoCheckoutWarningWindow(
        AutoCheckoutWarningViewModel viewModel,
        IAppStateService appStateService)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _appStateService = appStateService;

        DataContext = _viewModel;

        Closing += AutoCheckoutWarningWindow_OnClosing;
    }

    public void ShowWarning(
        TimeSpan remainingTime)
    {
        _viewModel.Prepare(
            remainingTime);

        Show();
        Activate();
        Focus();
    }

    private async void OkButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        OkButton.IsEnabled = false;

        try
        {
            /*
             * User clicked OK on the warning.
             * This means user is back before auto-checkout finished.
             *
             * Move AppState from IdleLocked to ResumePending so
             * IdleMonitorWorker stops counting toward auto-checkout.
             */
            await _appStateService.OnAutoCheckoutWarningAcknowledgedAsync();

            Hide();
        }
        finally
        {
            OkButton.IsEnabled = true;
        }
    }

    private void AutoCheckoutWarningWindow_OnClosing(
        object? sender,
        CancelEventArgs e)
    {
        if (_allowClose)
            return;

        e.Cancel = true;
        Hide();
    }

    public void AllowCloseForShutdown()
    {
        _allowClose = true;
    }
}
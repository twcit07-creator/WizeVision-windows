using System.ComponentModel;
using System.Windows;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class LockWindow : Window
{
    private readonly LockViewModel _viewModel;
    private bool _allowClose;

    public LockWindow(
    LockViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        Closing += LockWindow_OnClosing;
    }

    public void ShowForIdleLock(
        DateTimeOffset idleStartedUtc)
    {
        _viewModel.PrepareForIdleLock(
            idleStartedUtc);

        Show();
        Activate();
        Focus();
    }

    private async void ContinueButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        ContinueButton.IsEnabled = false;

        try
        {
            var success = await _viewModel.SubmitReasonAsync();

            if (!success)
                return;

            Hide();
        }
        finally
        {
            ContinueButton.IsEnabled = true;
        }
    }

    private void LockWindow_OnClosing(
        object? sender,
        CancelEventArgs e)
    {
        if (_allowClose)
            return;

        if (_viewModel.CanCloseWindow)
            return;

        e.Cancel = true;

        WindowState = WindowState.Maximized;
        Activate();
        Focus();
    }

    public void AllowCloseForShutdown()
    {
        _allowClose = true;
    }
}
using System.ComponentModel;
using System.Windows;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class ResumeWindow : Window
{
    private readonly ResumeViewModel _viewModel;
    private bool _allowClose;

    public ResumeWindow(
    ResumeViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        Closing += ResumeWindow_OnClosing;
    }

    public void ShowForResume()
    {
        _viewModel.PrepareForResume();

        Show();
        Activate();
        Focus();
    }

    private async void ResumeButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        ResumeButton.IsEnabled = false;

        try
        {
            var success = await _viewModel.SubmitReasonAsync();

            if (!success)
                return;
            
            Hide();
        }
        finally
        {
            ResumeButton.IsEnabled = true;
        }
    }

    private void ResumeWindow_OnClosing(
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
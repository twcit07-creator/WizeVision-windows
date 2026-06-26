using System.ComponentModel;
using System.Windows;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class TrayStatusWindow : Window
{
    private readonly TrayStatusViewModel _viewModel;
    private bool _allowClose;

    public TrayStatusWindow(
        TrayStatusViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        Loaded += TrayStatusWindow_OnLoaded;
        Closing += TrayStatusWindow_OnClosing;
    }

    private async void TrayStatusWindow_OnLoaded(
        object sender,
        RoutedEventArgs e)
    {
        await _viewModel.RefreshAsync();
    }

    private async void RefreshButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        await _viewModel.RefreshAsync();
    }

    private void TrayStatusWindow_OnClosing(
        object? sender,
        CancelEventArgs e)
    {
        if (_allowClose)
            return;

        e.Cancel = true;
        Hide();
    }

    public async Task ShowStatusAsync()
    {
        await _viewModel.RefreshAsync();

        Show();
        Activate();
    }

    public void AllowCloseForShutdown()
    {
        _allowClose = true;
    }
}
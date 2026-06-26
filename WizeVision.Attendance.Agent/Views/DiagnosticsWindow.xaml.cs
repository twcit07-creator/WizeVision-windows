using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class DiagnosticsWindow : Window
{
    private readonly DiagnosticsViewModel _viewModel;
    private readonly DispatcherTimer _refreshTimer;

    private bool _allowClose;
    private bool _isRefreshing;

    public DiagnosticsWindow(
        DiagnosticsViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };

        _refreshTimer.Tick += RefreshTimer_OnTick;

        Loaded += DiagnosticsWindow_OnLoaded;
        Closing += DiagnosticsWindow_OnClosing;
        IsVisibleChanged += DiagnosticsWindow_OnIsVisibleChanged;
    }

    private async void DiagnosticsWindow_OnLoaded(
        object sender,
        RoutedEventArgs e)
    {
        await RefreshSafeAsync();
    }

    private async void RefreshButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        await RefreshSafeAsync();
    }

    private async void RefreshTimer_OnTick(
        object? sender,
        EventArgs e)
    {
        await RefreshSafeAsync();
    }

    private void ClearButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "Clear in-memory diagnostics logs?",
            "WizeVision Diagnostics",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        _viewModel.ClearInMemoryLogs();
    }

    private void DiagnosticsWindow_OnClosing(
        object? sender,
        CancelEventArgs e)
    {
        if (_allowClose)
        {
            _refreshTimer.Stop();
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void DiagnosticsWindow_OnIsVisibleChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _refreshTimer.Start();
            return;
        }

        _refreshTimer.Stop();
    }

    private async Task RefreshSafeAsync()
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;

        try
        {
            await _viewModel.RefreshAsync();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    public async Task ShowDiagnosticsAsync()
    {
        await RefreshSafeAsync();

        Show();
        Activate();

        _refreshTimer.Start();
    }

    public void AllowCloseForShutdown()
    {
        _allowClose = true;
        _refreshTimer.Stop();
    }
}
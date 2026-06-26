using System.Drawing;
using System.IO;
using System.Windows;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;
using WizeVision.Attendance.Agent.Views;
using Forms = System.Windows.Forms;
using Application = System.Windows.Application;

namespace WizeVision.Attendance.Agent.Tray;

public sealed class TrayService : ITrayService
{
    private readonly IAppStateService _appStateService;
    private readonly LoginWindow _loginWindow;
    private readonly TrayStatusWindow _trayStatusWindow;
    private readonly DiagnosticsWindow _diagnosticsWindow;
    private readonly ILogger<TrayService> _logger;

    private Forms.NotifyIcon? _notifyIcon;
    private Forms.ToolStripMenuItem? _statusMenuItem;
    private Forms.ToolStripMenuItem? _manualCheckoutMenuItem;
    private Forms.ToolStripMenuItem? _breakMenuItem;

    public TrayService(
        IAppStateService appStateService,
        LoginWindow loginWindow,
        TrayStatusWindow trayStatusWindow,
        DiagnosticsWindow diagnosticsWindow,
        ILogger<TrayService> logger)
    {
        _appStateService = appStateService;
        _loginWindow = loginWindow;
        _trayStatusWindow = trayStatusWindow;
        _diagnosticsWindow = diagnosticsWindow;
        _logger = logger;
    }

    public void Initialize()
    {
        if (_notifyIcon is not null)
            return;

        var contextMenu = new Forms.ContextMenuStrip();

        _statusMenuItem = new Forms.ToolStripMenuItem("Status: Starting");
        _statusMenuItem.Enabled = false;

        var showStatusMenuItem = new Forms.ToolStripMenuItem("Show Status");
        showStatusMenuItem.Click += async (_, _) => await ShowStatusWindowAsync();

        var showLoginMenuItem = new Forms.ToolStripMenuItem("Show Login");
        showLoginMenuItem.Click += (_, _) => ShowLoginWindow();

        _manualCheckoutMenuItem = new Forms.ToolStripMenuItem("Manual Checkout");
        _manualCheckoutMenuItem.Click += async (_, _) => await ManualCheckoutAsync();

        _breakMenuItem = new Forms.ToolStripMenuItem("Start Break");
        _breakMenuItem.Click += async (_, _) => await ToggleBreakAsync();

        var diagnosticsMenuItem = new Forms.ToolStripMenuItem("Diagnostics / Logs");
        diagnosticsMenuItem.Click += async (_, _) => await ShowDiagnosticsWindowAsync();

        var exitMenuItem = new Forms.ToolStripMenuItem("Exit");
        exitMenuItem.Click += (_, _) => ExitApplication();

        contextMenu.Items.Add(_statusMenuItem);
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        contextMenu.Items.Add(showStatusMenuItem);
        contextMenu.Items.Add(showLoginMenuItem);
        contextMenu.Items.Add(_breakMenuItem);
        contextMenu.Items.Add(_manualCheckoutMenuItem);
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        contextMenu.Items.Add(diagnosticsMenuItem);
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        contextMenu.Items.Add(exitMenuItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "WizeVision Attendance",
            Visible = true,
            ContextMenuStrip = contextMenu
        };

        _notifyIcon.DoubleClick += async (_, _) => await ShowStatusWindowAsync();

        _appStateService.StateChanged += AppStateService_OnStateChanged;

        UpdateTrayStatus(
            _appStateService.CurrentState);

        _logger.LogInformation(
            "Tray service initialized.");
    }

    private void AppStateService_OnStateChanged(
        object? sender,
        AppStateChangedEventArgs e)
    {
        UpdateTrayStatus(
            e.NewState);

        switch (e.NewState)
        {
            case AppState.Working:
                ShowBalloon(
                    "WizeVision Attendance",
                    "You are checked in and attendance is running.",
                    Forms.ToolTipIcon.Info);
                break;

            case AppState.IdleLocked:
                ShowBalloon(
                    "Idle detected",
                    "Please select a reason to continue.",
                    Forms.ToolTipIcon.Warning);
                break;

            case AppState.OnBreak:
                ShowBalloon(
                    "On break",
                    "Break is running. End break when you return.",
                    Forms.ToolTipIcon.Info);
                break;

            case AppState.AutoCheckedOut:
                ShowBalloon(
                    "Auto checked-out",
                    "You were auto checked-out due to inactivity.",
                    Forms.ToolTipIcon.Warning);
                break;

            case AppState.LoggedOut:
                ShowBalloon(
                    "Logged out",
                    "Please login again to continue attendance.",
                    Forms.ToolTipIcon.Info);
                break;
        }
    }

    private void UpdateTrayStatus(
        AppState state)
    {
        if (_statusMenuItem is not null)
            _statusMenuItem.Text = $"Status: {state}";

        if (_manualCheckoutMenuItem is not null)
        {
            _manualCheckoutMenuItem.Enabled =
                state == AppState.Working ||
                state == AppState.IdleLocked ||
                state == AppState.AutoCheckedOut;
        }

        if (_breakMenuItem is not null)
        {
            _breakMenuItem.Enabled =
                state == AppState.Working ||
                state == AppState.OnBreak;

            _breakMenuItem.Text =
                state == AppState.OnBreak
                    ? "End Break"
                    : "Start Break";
        }

        if (_notifyIcon is not null)
            _notifyIcon.Text = $"WizeVision Attendance - {state}";
    }

    private async Task ManualCheckoutAsync()
    {
        var result = Forms.MessageBox.Show(
            "Do you want to manually checkout now?",
            "WizeVision Attendance",
            Forms.MessageBoxButtons.YesNo,
            Forms.MessageBoxIcon.Question);

        if (result != Forms.DialogResult.Yes)
            return;

        try
        {
            await _appStateService.OnManualCheckoutAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Manual checkout failed from tray.");

            Forms.MessageBox.Show(
                "Manual checkout failed. Please open Diagnostics / Logs for details.",
                "WizeVision Attendance",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Error);
        }
    }

    private async Task ShowStatusWindowAsync()
    {
        await RunOnUiThreadAsync(
            async () =>
            {
                await _trayStatusWindow.ShowStatusAsync();
            });
    }

    private void ShowLoginWindow()
    {
        Application.Current.Dispatcher.Invoke(
            () =>
            {
                _loginWindow.ShowForLogin();
            });
    }

    private async Task ShowDiagnosticsWindowAsync()
    {
        await RunOnUiThreadAsync(
            async () =>
            {
                await _diagnosticsWindow.ShowDiagnosticsAsync();
            });
    }

    private void ExitApplication()
    {
        if (_appStateService.CurrentState is AppState.Working
            or AppState.IdleLocked
            or AppState.AutoCheckedOut)
        {
            Forms.MessageBox.Show(
                "You are currently checked in.\n\nPlease use Manual Checkout before exiting the attendance agent.",
                "WizeVision Attendance",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Warning);

            return;
        }

        var result = Forms.MessageBox.Show(
            "Exit WizeVision Attendance Agent?",
            "WizeVision Attendance",
            Forms.MessageBoxButtons.YesNo,
            Forms.MessageBoxIcon.Question);

        if (result != Forms.DialogResult.Yes)
            return;

        Application.Current.Dispatcher.Invoke(
            () =>
            {
                Application.Current.Shutdown();
            });
    }

    private void ShowBalloon(
        string title,
        string message,
        Forms.ToolTipIcon icon)
    {
        if (_notifyIcon is null)
            return;

        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = icon;
        _notifyIcon.ShowBalloonTip(3000);
    }

    private static Icon LoadIcon()
    {
        var baseDirectory = AppContext.BaseDirectory;
        var iconPath = Path.Combine(
            baseDirectory,
            "Assets",
            "Logo.ico");

        if (File.Exists(iconPath))
            return new Icon(iconPath);

        return SystemIcons.Application;
    }

    public void UpdateStatus(
    string status)
    {
        if (_statusMenuItem is not null)
            _statusMenuItem.Text = $"Status: {status}";

        if (_notifyIcon is not null)
            _notifyIcon.Text = $"WizeVision Attendance - {status}";
    }

    public void ShowNotification(
        string title,
        string message)
    {
        ShowBalloon(
            title,
            message,
            Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _appStateService.StateChanged -= AppStateService_OnStateChanged;

        if (_notifyIcon is null)
            return;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _notifyIcon = null;
    }

    private static async Task RunOnUiThreadAsync(Func<Task> action)
    {
        if (Application.Current.Dispatcher.CheckAccess())
        {
            await action();
            return;
        }

        // InvokeAsync returns DispatcherOperation<Task>, awaiting it gives us the inner Task
        Task innerTask = await Application.Current.Dispatcher.InvokeAsync(action);

        // Now await the actual async work completing on the UI thread
        await innerTask;
    }

    private async Task ToggleBreakAsync()
    {
        try
        {
            if (_appStateService.CurrentState == AppState.Working)
            {
                var result = Forms.MessageBox.Show(
                    "Start break now?",
                    "WizeVision Attendance",
                    Forms.MessageBoxButtons.YesNo,
                    Forms.MessageBoxIcon.Question);

                if (result != Forms.DialogResult.Yes)
                    return;

                await _appStateService.OnBreakStartAsync();

                ShowBalloon(
                    "Break started",
                    "You are now on break.",
                    Forms.ToolTipIcon.Info);

                return;
            }

            if (_appStateService.CurrentState == AppState.OnBreak)
            {
                var result = Forms.MessageBox.Show(
                    "End break and resume work?",
                    "WizeVision Attendance",
                    Forms.MessageBoxButtons.YesNo,
                    Forms.MessageBoxIcon.Question);

                if (result != Forms.DialogResult.Yes)
                    return;

                await _appStateService.OnBreakEndAsync();

                ShowBalloon(
                    "Break ended",
                    "You are back to working state.",
                    Forms.ToolTipIcon.Info);

                return;
            }

            Forms.MessageBox.Show(
                "Break can only be started or ended while you are checked in.",
                "WizeVision Attendance",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Break toggle failed from tray.");

            Forms.MessageBox.Show(
                "Break action failed. Please open Diagnostics / Logs for details.",
                "WizeVision Attendance",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Error);
        }
    }
}
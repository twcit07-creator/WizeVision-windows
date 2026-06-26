using System.ComponentModel;
using System.Windows;
using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Views;
using Forms = System.Windows.Forms;
using Application = System.Windows.Application;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Owns all lock-screen UI.
/// 
/// Important:
/// - Shows one main interactive window on primary monitor.
/// - Shows black topmost blocker windows on all secondary monitors.
/// - Prevents old warning/idle/resume windows from staying above login.
/// - Keeps App.xaml.cs simple and prevents UI state mismatch.
/// </summary>
public sealed class ScreenLockService : IScreenLockService
{
    private readonly LoginWindow _loginWindow;
    private readonly LockWindow _lockWindow;
    private readonly ResumeWindow _resumeWindow;
    private readonly AutoCheckoutWarningWindow _warningWindow;
    private readonly ILogger<ScreenLockService> _logger;

    private readonly List<Window> _secondaryBlockers = new();

    private bool _disposed;

    public ScreenLockService(
        LoginWindow loginWindow,
        LockWindow lockWindow,
        ResumeWindow resumeWindow,
        AutoCheckoutWarningWindow warningWindow,
        ILogger<ScreenLockService> logger)
    {
        _loginWindow = loginWindow;
        _lockWindow = lockWindow;
        _resumeWindow = resumeWindow;
        _warningWindow = warningWindow;
        _logger = logger;
    }

    public void ShowLogin(string? message = null)
    {
        RunOnUiThread(() =>
        {
            _logger.LogInformation("Showing login lock screen.");

            HideContentWindows();
            EnsureSecondaryBlockers();

            PreparePrimaryLockWindow(_loginWindow);
            _loginWindow.ShowForLogin(message);

            BringToFront(_loginWindow);
        });
    }

    public void ShowIdleLock(DateTimeOffset idleStartedUtc)
    {
        RunOnUiThread(() =>
        {
            _logger.LogInformation(
                "Showing idle lock screen. IdleStartedUtc={IdleStartedUtc}",
                idleStartedUtc.ToUniversalTime().ToString("O"));

            HideContentWindows();
            EnsureSecondaryBlockers();

            PreparePrimaryLockWindow(_lockWindow);
            _lockWindow.ShowForIdleLock(idleStartedUtc);

            BringToFront(_lockWindow);
        });
    }

    public void ShowResumeReason()
    {
        RunOnUiThread(() =>
        {
            _logger.LogInformation("Showing resume reason lock screen.");

            HideContentWindows();
            EnsureSecondaryBlockers();

            PreparePrimaryLockWindow(_resumeWindow);
            _resumeWindow.ShowForResume();

            BringToFront(_resumeWindow);
        });
    }

    public void ShowAutoCheckoutWarning(TimeSpan remainingTime)
    {
        RunOnUiThread(() =>
        {
            /*
             * Warning is allowed to appear above the idle lock,
             * but it must never hide/remove the idle lock.
             * When auto-checkout completes, ShowLogin() will hide this window.
             */
            _logger.LogWarning(
                "Showing auto-checkout warning. RemainingSeconds={RemainingSeconds}",
                Math.Max(0, (int)Math.Ceiling(remainingTime.TotalSeconds)));

            _warningWindow.ShowWarning(remainingTime);
            BringToFront(_warningWindow);
        });
    }

    public void Unlock()
    {
        RunOnUiThread(() =>
        {
            _logger.LogInformation("Unlocking all lock screens.");

            HideContentWindows();
            CloseSecondaryBlockers();
        });
    }

    private void HideContentWindows()
    {
        SafeHide(_warningWindow);
        SafeHide(_resumeWindow);
        SafeHide(_lockWindow);
        SafeHide(_loginWindow);
    }

    private static void SafeHide(Window window)
    {
        try
        {
            if (window.IsVisible)
                window.Hide();
        }
        catch
        {
            // Never let UI cleanup break state transition.
        }
    }

    private void EnsureSecondaryBlockers()
    {
        CloseSecondaryBlockers();

        foreach (var screen in Forms.Screen.AllScreens)
        {
            if (screen.Primary)
                continue;

            var blocker = CreateSecondaryBlocker(screen);
            blocker.Show();

            _secondaryBlockers.Add(blocker);
        }

        _logger.LogInformation(
            "Secondary monitor blockers active. Count={Count}",
            _secondaryBlockers.Count);
    }

    private static Window CreateSecondaryBlocker(
        Forms.Screen screen)
    {
        var blocker = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Topmost = true,
            ShowActivated = true,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowState = WindowState.Normal,
            AllowsTransparency = false,
            Background = System.Windows.Media.Brushes.Black,
            Left = screen.Bounds.Left,
            Top = screen.Bounds.Top,
            Width = screen.Bounds.Width,
            Height = screen.Bounds.Height
        };

        CancelEventHandler closingHandler = (_, e) =>
        {
            e.Cancel = true;
            blocker.Activate();
            blocker.Focus();
        };

        blocker.Tag = closingHandler;
        blocker.Closing += closingHandler;

        blocker.Deactivated += (_, _) =>
        {
            if (blocker.IsVisible)
            {
                blocker.Topmost = false;
                blocker.Topmost = true;
                blocker.Activate();
            }
        };

        return blocker;
    }

    private void CloseSecondaryBlockers()
    {
        foreach (var blocker in _secondaryBlockers.ToList())
        {
            try
            {
                if (blocker.Tag is CancelEventHandler handler)
                    blocker.Closing -= handler;

                blocker.Close();
            }
            catch
            {
                // Ignore cleanup failure.
            }
        }

        _secondaryBlockers.Clear();
    }

    private static void PreparePrimaryLockWindow(Window window)
    {
        var primary = Forms.Screen.PrimaryScreen;

        if (primary is null)
            return;

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.NoResize;
        window.ShowInTaskbar = false;
        window.Topmost = true;
        window.ShowActivated = true;
        window.WindowState = WindowState.Normal;

        window.Left = primary.Bounds.Left;
        window.Top = primary.Bounds.Top;
        window.Width = primary.Bounds.Width;
        window.Height = primary.Bounds.Height;
    }

    private static void BringToFront(Window window)
    {
        if (!window.IsVisible)
            window.Show();

        window.Topmost = false;
        window.Topmost = true;
        window.Activate();
        window.Focus();
    }

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = Application.Current.Dispatcher;

        if (dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        RunOnUiThread(() =>
        {
            HideContentWindows();
            CloseSecondaryBlockers();
        });
    }
}
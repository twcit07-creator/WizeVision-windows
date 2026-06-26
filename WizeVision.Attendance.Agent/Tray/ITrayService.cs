namespace WizeVision.Attendance.Agent.Tray;

/// <summary>
/// Controls the Windows notification-area tray icon.
/// 
/// Responsibilities:
/// - Show app status from system tray.
/// - Open login window when needed.
/// - Open diagnostics/log window.
/// - Allow controlled app exit for IT/admin testing.
/// </summary>
public interface ITrayService : IDisposable
{
    /// <summary>
    /// Initializes and shows the tray icon.
    /// Call once during application startup.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Updates the tray tooltip/status text.
    /// </summary>
    void UpdateStatus(string status);

    /// <summary>
    /// Shows a small tray balloon notification.
    /// </summary>
    void ShowNotification(
        string title,
        string message);
}
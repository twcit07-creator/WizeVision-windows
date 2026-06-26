namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Central UI lock controller.
/// 
/// Rule:
/// App.xaml.cs and AppStateService should not directly manage multiple lock windows.
/// This service owns login/idle/resume/warning screen visibility and multi-monitor blockers.
/// </summary>
public interface IScreenLockService : IDisposable
{
    void ShowLogin(string? message = null);

    void ShowIdleLock(DateTimeOffset idleStartedUtc);

    void ShowResumeReason();

    void ShowAutoCheckoutWarning(TimeSpan remainingTime);

    void Unlock();
}
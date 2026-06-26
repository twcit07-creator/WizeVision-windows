namespace WizeVision.Attendance.Agent.Machine;

/// <summary>
/// Provides stable machine identity information sent to backend.
/// This is used for device binding, attendance tracking, heartbeat, and offline sync.
/// </summary>
public interface IMachineIdentityService
{
    /// <summary>
    /// Stable unique machine identifier.
    /// This should not be just Environment.MachineName because machine name can be changed.
    /// </summary>
    string MachineIdentifier { get; }

    /// <summary>
    /// Human-readable Windows machine name.
    /// </summary>
    string MachineName { get; }

    /// <summary>
    /// Current app version.
    /// </summary>
    string AppVersion { get; }
}
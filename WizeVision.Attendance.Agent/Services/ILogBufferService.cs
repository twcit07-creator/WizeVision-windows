namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Keeps latest log lines in memory for the Diagnostics window.
/// This is safe for production because it does not store tokens or PINs.
/// </summary>
public interface ILogBufferService
{
    /// <summary>
    /// Adds one sanitized log line to the memory buffer.
    /// </summary>
    void Add(string line);

    /// <summary>
    /// Returns latest log lines from oldest to newest.
    /// </summary>
    IReadOnlyList<string> GetLatestLines();

    /// <summary>
    /// Clears in-memory logs only.
    /// Physical log files are not deleted.
    /// </summary>
    void Clear();
}
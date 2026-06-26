namespace WizeVision.Attendance.Agent.Configuration;

public sealed class DiagnosticsOptions
{
    public const string SectionName = "Diagnostics";

    /// <summary>
    /// Allows opening the diagnostics/log window from tray.
    /// Keep true for production also, but never show tokens or PINs.
    /// </summary>
    public bool EnableDiagnosticsWindow { get; init; } = true;

    /// <summary>
    /// Number of latest log lines kept in memory for diagnostics window.
    /// </summary>
    public int InMemoryLogLineLimit { get; init; } = 500;

    /// <summary>
    /// Number of days to keep physical log files.
    /// </summary>
    public int LogRetentionDays { get; init; } = 14;

    public void Validate()
    {
        if (InMemoryLogLineLimit < 100)
            throw new InvalidOperationException("Diagnostics:InMemoryLogLineLimit must be at least 100.");

        if (LogRetentionDays <= 0)
            throw new InvalidOperationException("Diagnostics:LogRetentionDays must be greater than zero.");
    }
}
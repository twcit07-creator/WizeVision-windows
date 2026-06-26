namespace WizeVision.Attendance.Agent.Configuration;

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string Name { get; init; } = "WizeVision Attendance Agent";

    /// <summary>
    /// Backend and database timestamps must remain UTC.
    /// This timezone is only used for UI and diagnostics display.
    /// Example: Asia/Kolkata
    /// </summary>
    public string CompanyTimeZone { get; init; } = "Asia/Kolkata";

    public string Environment { get; init; } = "Development";

    public bool IsDevelopment =>
        string.Equals(Environment, "Development", StringComparison.OrdinalIgnoreCase);

    public bool IsProduction =>
        string.Equals(Environment, "Production", StringComparison.OrdinalIgnoreCase);
}
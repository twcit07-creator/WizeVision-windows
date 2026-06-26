namespace WizeVision.Attendance.Agent.Configuration;

public sealed class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>
    /// Base backend API URL.
    /// Example:
    /// http://192.168.31.118:8080/api/v1
    /// </summary>
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>
    /// Shared app key required by backend WindowsAppAuthFilter.
    /// Sent as X-App-Key header.
    /// </summary>
    public string WindowsAppKey { get; init; } = string.Empty;

    /// <summary>
    /// HTTP timeout in seconds.
    /// </summary>
    public int TimeoutSeconds { get; init; } = 15;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("Api:BaseUrl is missing in appsettings.json.");

        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out _))
            throw new InvalidOperationException("Api:BaseUrl is not a valid absolute URL.");

        if (string.IsNullOrWhiteSpace(WindowsAppKey))
            throw new InvalidOperationException("Api:WindowsAppKey is missing in appsettings.json.");

        if (TimeoutSeconds <= 0)
            throw new InvalidOperationException("Api:TimeoutSeconds must be greater than zero.");
    }
}
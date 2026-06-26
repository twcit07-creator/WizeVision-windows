using System.Net;

namespace WizeVision.Attendance.Agent.Core;

/// <summary>
/// Used when backend returns 401 Unauthorized.
/// This should never be treated as offline.
/// App should try refresh token once, then force login if refresh fails.
/// </summary>
public sealed class SessionExpiredException : Exception
{
    public SessionExpiredException(string message)
        : base(message)
    {
    }

    public SessionExpiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Used when backend responds with a known HTTP error.
/// 400, 403, and 422 are business/API errors and should not be queued offline.
/// </summary>
public sealed class ApiRequestException : Exception
{
    public HttpStatusCode StatusCode { get; }

    public string? ResponseBody { get; }

    public ApiRequestException(
        string message,
        HttpStatusCode statusCode,
        string? responseBody = null)
        : base(message)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public ApiRequestException(
        string message,
        HttpStatusCode statusCode,
        string? responseBody,
        Exception innerException)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public bool IsBusinessError =>
        StatusCode == HttpStatusCode.BadRequest ||
        StatusCode == HttpStatusCode.Forbidden ||
        (int)StatusCode == 422;
}

/// <summary>
/// Used when local configuration is invalid.
/// App should stop during startup instead of running with wrong settings.
/// </summary>
public sealed class AppConfigurationException : Exception
{
    public AppConfigurationException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Used when local database/offline storage has invalid or corrupted state.
/// </summary>
public sealed class LocalStateException : Exception
{
    public LocalStateException(string message)
        : base(message)
    {
    }

    public LocalStateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
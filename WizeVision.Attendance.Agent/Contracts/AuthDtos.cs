using System.Text.Json.Serialization;

namespace WizeVision.Attendance.Agent.Contracts;

/// <summary>
/// Request body for Windows attendance PIN login.
/// Endpoint:
/// POST /api/v1/attendance/auth/pin-login
/// </summary>
public sealed class PinLoginRequest
{
    [JsonPropertyName("email")]
    public required string Email { get; init; }

    [JsonPropertyName("pin")]
    public required string Pin { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }

    [JsonPropertyName("machineName")]
    public required string MachineName { get; init; }

    [JsonPropertyName("appVersion")]
    public required string AppVersion { get; init; }
}

/// <summary>
/// Response data returned after successful PIN login.
/// sessionToken = access token.
/// refreshToken = long-lived token used to renew access token.
/// </summary>
public sealed class PinLoginResponse
{
    [JsonPropertyName("employeeId")]
    public Guid EmployeeId { get; init; }

    [JsonPropertyName("employeeCode")]
    public string? EmployeeCode { get; init; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; init; }

    [JsonPropertyName("email")]
    public string? Email { get; init; }

    [JsonPropertyName("role")]
    public string? Role { get; init; }

    [JsonPropertyName("department")]
    public string? Department { get; init; }

    [JsonPropertyName("sessionToken")]
    public required string SessionToken { get; init; }

    [JsonPropertyName("refreshToken")]
    public string? RefreshToken { get; init; }

    [JsonPropertyName("sessionExpiresInMs")]
    public long SessionExpiresInMs { get; init; }
}

/// <summary>
/// Response data returned from backend refresh endpoint.
/// Endpoint:
/// POST /api/v1/auth/refresh
/// Header:
/// X-Refresh-Token: refresh-token
/// </summary>
public sealed class AuthRefreshResponse
{
    [JsonPropertyName("accessToken")]
    public required string AccessToken { get; init; }

    [JsonPropertyName("refreshToken")]
    public string? RefreshToken { get; init; }

    [JsonPropertyName("expiresInMs")]
    public long ExpiresInMs { get; init; }
}
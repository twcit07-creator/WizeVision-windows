using System.Text.Json.Serialization;

namespace WizeVision.Attendance.Agent.Contracts;

/// <summary>
/// Standard API response wrapper used by the Spring Boot backend.
/// Expected backend shape:
/// {
///   "success": true,
///   "message": "...",
///   "data": { ... },
///   "errorCode": null
/// }
/// </summary>
public sealed class ApiResponse<T>
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("data")]
    public T? Data { get; init; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }

    public bool Failed => !Success;
}

/// <summary>
/// Non-generic response wrapper for endpoints that return no data.
/// </summary>
public sealed class ApiResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }

    public bool Failed => !Success;
}
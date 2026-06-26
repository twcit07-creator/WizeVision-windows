using System.Text.Json.Serialization;
using WizeVision.Attendance.Agent.Core;

namespace WizeVision.Attendance.Agent.Contracts;

/// <summary>
/// Offline sync request.
/// Backend/database timestamps must be UTC.
/// This payload is sent when locally queued events need to be pushed to backend.
/// Endpoint:
/// POST /api/v1/attendance/sync
/// </summary>
public sealed class OfflineSyncRequest
{
    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }

    [JsonPropertyName("events")]
    public required IReadOnlyList<OfflineSyncEvent> Events { get; init; }
}

/// <summary>
/// Single offline attendance event.
/// localEventId is used by Windows app to match backend sync result with local queue item.
/// </summary>
public sealed class OfflineSyncEvent
{
    [JsonPropertyName("eventType")]
    public required AttendanceEventType EventType { get; init; }

    [JsonPropertyName("eventTime")]
    public required DateTimeOffset EventTime { get; init; }

    [JsonPropertyName("localEventId")]
    public required string LocalEventId { get; init; }

    [JsonPropertyName("notes")]
    public string? Notes { get; init; }
}

/// <summary>
/// Backend response after processing offline sync.
/// </summary>
public sealed class OfflineSyncResponse
{
    [JsonPropertyName("totalReceived")]
    public int TotalReceived { get; init; }

    [JsonPropertyName("successCount")]
    public int SuccessCount { get; init; }

    [JsonPropertyName("failedCount")]
    public int FailedCount { get; init; }

    [JsonPropertyName("results")]
    public IReadOnlyList<OfflineSyncResult> Results { get; init; } = [];
}

/// <summary>
/// Per-event sync result from backend.
/// </summary>
public sealed class OfflineSyncResult
{
    [JsonPropertyName("localEventId")]
    public string? LocalEventId { get; init; }

    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }
}
using System.Text.Json.Serialization;
using WizeVision.Attendance.Agent.Core;

namespace WizeVision.Attendance.Agent.Contracts;

/// <summary>
/// Generic attendance event request.
/// Backend/database timestamps must be UTC.
/// UI may format separately in IST.
/// Endpoint:
/// POST /api/v1/attendance/event
/// </summary>
public sealed class AttendanceEventRequest
{
    [JsonPropertyName("eventType")]
    public required AttendanceEventType EventType { get; init; }

    [JsonPropertyName("eventTime")]
    public required DateTimeOffset EventTime { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }

    [JsonPropertyName("machineName")]
    public required string MachineName { get; init; }

    [JsonPropertyName("notes")]
    public string? Notes { get; init; }
}

/// <summary>
/// Heartbeat request.
/// Send only while user is in Working state.
/// Endpoint:
/// POST /api/v1/attendance/heartbeat
/// </summary>
public sealed class HeartbeatRequest
{
    [JsonPropertyName("heartbeatTime")]
    public required DateTimeOffset HeartbeatTime { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }

    [JsonPropertyName("machineName")]
    public required string MachineName { get; init; }

    [JsonPropertyName("appVersion")]
    public required string AppVersion { get; init; }
}

/// <summary>
/// Idle start request.
/// Endpoint:
/// POST /api/v1/attendance/idle-start
/// </summary>
public sealed class IdleStartRequest
{
    [JsonPropertyName("idleStartActual")]
    public required DateTimeOffset IdleStartActual { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }
}

/// <summary>
/// Idle end request.
/// Endpoint:
/// POST /api/v1/attendance/idle-end
/// </summary>
public sealed class IdleEndRequest
{
    [JsonPropertyName("returnTime")]
    public required DateTimeOffset ReturnTime { get; init; }

    [JsonPropertyName("reason")]
    public required IdleReason Reason { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }
}

/// <summary>
/// Auto checkout request.
/// Endpoint:
/// POST /api/v1/attendance/auto-checkout
/// </summary>
public sealed class AutoCheckoutRequest
{
    [JsonPropertyName("checkoutTime")]
    public required DateTimeOffset CheckoutTime { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }

    [JsonPropertyName("reason")]
    public string Reason { get; init; } = "AUTO_CHECKOUT_AFTER_IDLE";
}

/// <summary>
/// Resume request after local auto-checkout state.
/// Endpoint:
/// POST /api/v1/attendance/resume
/// </summary>
public sealed class ResumeRequest
{
    [JsonPropertyName("resumeTime")]
    public required DateTimeOffset ResumeTime { get; init; }

    [JsonPropertyName("reason")]
    public required IdleReason Reason { get; init; }

    [JsonPropertyName("machineIdentifier")]
    public required string MachineIdentifier { get; init; }
}

/// <summary>
/// Backend response after resume attempt.
/// </summary>
public sealed class ResumeResponse
{
    [JsonPropertyName("canResume")]
    public bool CanResume { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("autoCheckoutTime")]
    public DateTimeOffset? AutoCheckoutTime { get; init; }

    [JsonPropertyName("totalWorkMinutesToday")]
    public int? TotalWorkMinutesToday { get; init; }
}
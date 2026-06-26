namespace WizeVision.Attendance.Agent.Core;

/// <summary>
/// Attendance event types sent to backend.
/// These names must match backend enum values exactly.
/// </summary>
public enum AttendanceEventType
{
    CHECK_IN = 0,

    CHECK_OUT = 1,

    IDLE_START = 2,

    IDLE_END = 3,

    BREAK_START = 4,

    BREAK_END = 5,

    HEARTBEAT = 6,

    AUTO_CHECKOUT = 7,

    RESUME = 8
}
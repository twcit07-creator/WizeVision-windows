namespace WizeVision.Attendance.Agent.Core;

/// <summary>
/// Idle reason values sent to backend.
/// These names must match backend IdleReason enum values exactly.
/// </summary>
public enum IdleReason
{
    WASHROOM_BREAK = 0,

    TEA_BREAK = 1,

    LUNCH_BREAK = 2,

    IN_MEETING = 3,

    PROJECT_DISCUSSION = 4
}
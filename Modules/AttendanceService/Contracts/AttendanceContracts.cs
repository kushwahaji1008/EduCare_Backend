namespace EduCore.Modules.Attendance.Contracts;

public enum AttendanceSessionType
{
    Daily = 1,
    Period = 2,
    Batch = 3,
    Event = 4
}

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    HalfDay = 4,
    Leave = 5,
    Excused = 6
}

public static class AttendanceModuleInfo
{
    public const string Name = "Attendance";
    public const string TargetRelease = "R4";
}

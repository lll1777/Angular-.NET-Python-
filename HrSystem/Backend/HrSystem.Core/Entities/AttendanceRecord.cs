namespace HrSystem.Core.Enums;

public enum UserRole
{
    Employee = 1,
    TeamLeader = 2,
    DepartmentManager = 3,
    Admin = 4
}

public enum AttendanceStatus
{
    Scheduled = 0,
    CheckedIn = 1,
    CheckedOut = 2,
    Late = 3,
    EarlyLeave = 4,
    Absent = 5,
    Leave = 6,
    Overtime = 7
}

public enum LeaveType
{
    Annual = 1,
    Sick = 2,
    Personal = 3,
    Maternity = 4,
    Paternity = 5
}

public enum OvertimeType
{
    Weekday = 1,
    Weekend = 2,
    Holiday = 3
}

public enum ApprovalStatus
{
    Draft = 0,
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public enum SalaryStatus
{
    Pending = 0,
    Calculated = 1,
    Approved = 2,
    Paid = 3,
    Cancelled = 4
}

public enum ShiftType
{
    Morning = 1,
    Afternoon = 2,
    Night = 3,
    Flexible = 4
}

public enum AbnormalType
{
    Late = 1,
    EarlyLeave = 2,
    Absent = 3,
    ClockInMissing = 4,
    ClockOutMissing = 5,
    UnusualTime = 6,
    LocationMismatch = 7
}

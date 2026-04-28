using HrSystem.Core.Enums;

namespace HrSystem.Core.Entities;

public class AttendanceRecord : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateTime Date { get; set; }
    public DateTime? ClockInTime { get; set; }
    public DateTime? ClockOutTime { get; set; }
    public string? ClockInLocation { get; set; }
    public string? ClockOutLocation { get; set; }
    public string? ClockInDevice { get; set; }
    public string? ClockOutDevice { get; set; }
    public string? ClockInIP { get; set; }
    public string? ClockOutIP { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Scheduled;
    public ShiftType ShiftType { get; set; } = ShiftType.Morning;
    public string ScheduledStartTime { get; set; } = "09:00";
    public string ScheduledEndTime { get; set; } = "18:00";
    public decimal WorkHours { get; set; }
    public decimal RegularHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal NightShiftHours { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public bool HasCrossDay { get; set; }
    public bool HasCrossMonth { get; set; }
    public int CrossDayCount { get; set; }
    public string? WorkHourBreakdownJson { get; set; }
    public string? Remark { get; set; }
    public bool IsManualAdjustment { get; set; }
    public Guid? AdjustedBy { get; set; }
    public DateTime? AdjustedAt { get; set; }
}

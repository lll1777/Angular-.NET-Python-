using HrSystem.Core.Entities;
using HrSystem.Core.Enums;

namespace HrSystem.Core.Services;

public class WorkHourCalculationService
{
    private const decimal StandardWorkHoursPerDay = 8.0m;
    private const decimal DailyRestHours = 1.0m;
    private const int NightShiftStartHour = 22;
    private const int NightShiftEndHour = 6;
    private const decimal OvertimeMultiplierWeekday = 1.5m;
    private const decimal OvertimeMultiplierWeekend = 2.0m;
    private const decimal OvertimeMultiplierHoliday = 3.0m;
    private const decimal NightShiftAllowancePerHour = 5.0m;

    public WorkHourCalculationResult CalculateWorkHours(
        AttendanceRecord record,
        ShiftSchedule? schedule = null,
        List<DateTime>? holidays = null)
    {
        if (!record.ClockInTime.HasValue || !record.ClockOutTime.HasValue)
        {
            return new WorkHourCalculationResult
            {
                TotalHours = 0,
                RegularHours = 0,
                OvertimeHours = 0,
                NightShiftHours = 0,
                DailyBreakdown = new List<DailyWorkBreakdown>()
            };
        }

        var clockIn = record.ClockInTime.Value;
        var clockOut = record.ClockOutTime.Value;

        if (clockOut <= clockIn)
        {
            return new WorkHourCalculationResult
            {
                TotalHours = 0,
                RegularHours = 0,
                OvertimeHours = 0,
                NightShiftHours = 0,
                DailyBreakdown = new List<DailyWorkBreakdown>(),
                HasError = true,
                ErrorMessage = "下班时间必须晚于上班时间"
            };
        }

        holidays ??= new List<DateTime>();

        var breakdown = CalculateDailyBreakdown(clockIn, clockOut, schedule, holidays);
        
        var totalHours = breakdown.Sum(b => b.WorkHours);
        var nightShiftHours = breakdown.Sum(b => b.NightShiftHours);
        
        var (regularHours, overtimeHours) = CalculateRegularAndOvertimeHours(breakdown, schedule, holidays);

        var lateMinutes = CalculateLateMinutes(record, schedule);
        var earlyLeaveMinutes = CalculateEarlyLeaveMinutes(record, schedule);

        return new WorkHourCalculationResult
        {
            TotalHours = totalHours,
            RegularHours = regularHours,
            OvertimeHours = overtimeHours,
            NightShiftHours = nightShiftHours,
            LateMinutes = lateMinutes,
            EarlyLeaveMinutes = earlyLeaveMinutes,
            DailyBreakdown = breakdown,
            CrossDayCount = CalculateCrossDayCount(clockIn, clockOut),
            CrossMonthCount = CalculateCrossMonthCount(clockIn, clockOut),
            HasCrossDay = clockIn.Date != clockOut.Date,
            HasCrossMonth = clockIn.Month != clockOut.Month || clockIn.Year != clockOut.Year
        };
    }

    private List<DailyWorkBreakdown> CalculateDailyBreakdown(
        DateTime clockIn,
        DateTime clockOut,
        ShiftSchedule? schedule,
        List<DateTime> holidays)
    {
        var breakdown = new List<DailyWorkBreakdown>();
        
        var currentDate = clockIn.Date;
        var endDate = clockOut.Date;

        while (currentDate <= endDate)
        {
            var dayStart = currentDate;
            var dayEnd = currentDate.AddDays(1);

            var segmentStart = clockIn > dayStart ? clockIn : dayStart;
            var segmentEnd = clockOut < dayEnd ? clockOut : dayEnd;

            if (segmentStart < segmentEnd)
            {
                var workHours = (decimal)(segmentEnd - segmentStart).TotalHours;
                var nightShiftHours = CalculateNightShiftHours(segmentStart, segmentEnd);
                var isWeekend = currentDate.DayOfWeek == DayOfWeek.Saturday || 
                               currentDate.DayOfWeek == DayOfWeek.Sunday;
                var isHoliday = holidays.Any(h => h.Date == currentDate);

                var segmentBreakdown = new DailyWorkBreakdown
                {
                    Date = currentDate,
                    ClockInSegment = segmentStart,
                    ClockOutSegment = segmentEnd,
                    WorkHours = workHours,
                    NightShiftHours = nightShiftHours,
                    IsWeekend = isWeekend,
                    IsHoliday = isHoliday,
                    Year = currentDate.Year,
                    Month = currentDate.Month,
                    Day = currentDate.Day
                };

                breakdown.Add(segmentBreakdown);
            }

            currentDate = currentDate.AddDays(1);
        }

        return breakdown;
    }

    private decimal CalculateNightShiftHours(DateTime start, DateTime end)
    {
        decimal nightHours = 0;
        var current = start;

        while (current < end)
        {
            var nextHour = current.AddHours(1);
            if (nextHour > end) nextHour = end;

            if (current.Hour >= NightShiftStartHour || current.Hour < NightShiftEndHour)
            {
                nightHours += (decimal)(nextHour - current).TotalHours;
            }

            current = nextHour;
        }

        return Math.Round(nightHours, 2);
    }

    private (decimal regularHours, decimal overtimeHours) CalculateRegularAndOvertimeHours(
        List<DailyWorkBreakdown> breakdown,
        ShiftSchedule? schedule,
        List<DateTime> holidays)
    {
        decimal regularHours = 0;
        decimal overtimeHours = 0;

        foreach (var day in breakdown)
        {
            if (day.IsHoliday)
            {
                overtimeHours += day.WorkHours;
            }
            else if (day.IsWeekend)
            {
                if (schedule?.ShiftType == ShiftType.Night)
                {
                    regularHours += Math.Min(day.WorkHours, StandardWorkHoursPerDay);
                    if (day.WorkHours > StandardWorkHoursPerDay)
                    {
                        overtimeHours += day.WorkHours - StandardWorkHoursPerDay;
                    }
                }
                else
                {
                    overtimeHours += day.WorkHours;
                }
            }
            else
            {
                regularHours += Math.Min(day.WorkHours, StandardWorkHoursPerDay);
                if (day.WorkHours > StandardWorkHoursPerDay)
                {
                    overtimeHours += day.WorkHours - StandardWorkHoursPerDay;
                }
            }
        }

        return (Math.Round(regularHours, 2), Math.Round(overtimeHours, 2));
    }

    private int CalculateLateMinutes(AttendanceRecord record, ShiftSchedule? schedule)
    {
        if (!record.ClockInTime.HasValue || schedule == null)
            return 0;

        var scheduledStartTime = schedule.Date.Date + TimeSpan.Parse(schedule.StartTime);
        
        if (record.ClockInTime.Value > scheduledStartTime.AddMinutes(15))
        {
            return (int)(record.ClockInTime.Value - scheduledStartTime).TotalMinutes;
        }

        return 0;
    }

    private int CalculateEarlyLeaveMinutes(AttendanceRecord record, ShiftSchedule? schedule)
    {
        if (!record.ClockOutTime.HasValue || schedule == null)
            return 0;

        var scheduledEndTime = schedule.Date.Date + TimeSpan.Parse(schedule.EndTime);
        
        if (scheduledEndTime.Day != schedule.Date.Day)
        {
            scheduledEndTime = schedule.Date.AddDays(1).Date + TimeSpan.Parse(schedule.EndTime);
        }
        
        if (record.ClockOutTime.Value < scheduledEndTime.AddMinutes(-15))
        {
            return (int)(scheduledEndTime - record.ClockOutTime.Value).TotalMinutes;
        }

        return 0;
    }

    private int CalculateCrossDayCount(DateTime start, DateTime end)
    {
        return (int)(end.Date - start.Date).TotalDays;
    }

    private int CalculateCrossMonthCount(DateTime start, DateTime end)
    {
        return (end.Year - start.Year) * 12 + (end.Month - start.Month);
    }

    public OvertimeCalculationResult CalculateOvertimePay(
        decimal overtimeHours,
        OvertimeType type,
        decimal hourlyRate,
        bool isNightShift = false)
    {
        var multiplier = type switch
        {
            OvertimeType.Weekday => OvertimeMultiplierWeekday,
            OvertimeType.Weekend => OvertimeMultiplierWeekend,
            OvertimeType.Holiday => OvertimeMultiplierHoliday,
            _ => OvertimeMultiplierWeekday
        };

        var overtimePay = overtimeHours * hourlyRate * multiplier;
        var nightShiftAllowance = isNightShift ? overtimeHours * NightShiftAllowancePerHour : 0;

        return new OvertimeCalculationResult
        {
            OvertimeHours = overtimeHours,
            OvertimeType = type,
            HourlyRate = hourlyRate,
            Multiplier = multiplier,
            OvertimePay = Math.Round(overtimePay, 2),
            NightShiftAllowance = Math.Round(nightShiftAllowance, 2),
            TotalPay = Math.Round(overtimePay + nightShiftAllowance, 2)
        };
    }

    public MonthlyAttendanceSummary CalculateMonthlySummary(
        List<AttendanceRecord> records,
        int year,
        int month,
        List<ShiftSchedule> schedules,
        List<DateTime> holidays)
    {
        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var summary = new MonthlyAttendanceSummary
        {
            Year = year,
            Month = month,
            TotalDays = records.Count,
            AttendanceDays = 0,
            LateDays = 0,
            EarlyLeaveDays = 0,
            AbsentDays = 0,
            LeaveDays = 0,
            OvertimeDays = 0,
            TotalWorkHours = 0,
            RegularHours = 0,
            OvertimeHours = 0,
            NightShiftHours = 0,
            TotalLateMinutes = 0,
            TotalEarlyLeaveMinutes = 0
        };

        var workHourService = new WorkHourCalculationService();

        foreach (var record in records)
        {
            if (record.Date < monthStart || record.Date > monthEnd)
                continue;

            var schedule = schedules.FirstOrDefault(s => 
                s.EmployeeId == record.EmployeeId && 
                s.Date.Date == record.Date.Date);

            var calculation = workHourService.CalculateWorkHours(record, schedule, holidays);

            foreach (var breakdown in calculation.DailyBreakdown)
            {
                if (breakdown.Year == year && breakdown.Month == month)
                {
                    summary.TotalWorkHours += breakdown.WorkHours;
                    summary.NightShiftHours += breakdown.NightShiftHours;
                }
            }

            summary.RegularHours += calculation.RegularHours;
            summary.OvertimeHours += calculation.OvertimeHours;
            summary.TotalLateMinutes += calculation.LateMinutes;
            summary.TotalEarlyLeaveMinutes += calculation.EarlyLeaveMinutes;

            switch (record.Status)
            {
                case AttendanceStatus.CheckedIn:
                case AttendanceStatus.CheckedOut:
                    summary.AttendanceDays++;
                    break;
                case AttendanceStatus.Late:
                    summary.AttendanceDays++;
                    summary.LateDays++;
                    break;
                case AttendanceStatus.EarlyLeave:
                    summary.AttendanceDays++;
                    summary.EarlyLeaveDays++;
                    break;
                case AttendanceStatus.Absent:
                    summary.AbsentDays++;
                    break;
                case AttendanceStatus.Leave:
                    summary.LeaveDays++;
                    break;
                case AttendanceStatus.Overtime:
                    summary.AttendanceDays++;
                    summary.OvertimeDays++;
                    break;
            }
        }

        summary.AttendanceRate = summary.TotalDays > 0 
            ? (decimal)summary.AttendanceDays / summary.TotalDays * 100 
            : 100;

        return summary;
    }
}

public class WorkHourCalculationResult
{
    public decimal TotalHours { get; set; }
    public decimal RegularHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal NightShiftHours { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public List<DailyWorkBreakdown> DailyBreakdown { get; set; } = new();
    public int CrossDayCount { get; set; }
    public int CrossMonthCount { get; set; }
    public bool HasCrossDay { get; set; }
    public bool HasCrossMonth { get; set; }
    public bool HasError { get; set; }
    public string? ErrorMessage { get; set; }
}

public class DailyWorkBreakdown
{
    public DateTime Date { get; set; }
    public DateTime ClockInSegment { get; set; }
    public DateTime ClockOutSegment { get; set; }
    public decimal WorkHours { get; set; }
    public decimal NightShiftHours { get; set; }
    public bool IsWeekend { get; set; }
    public bool IsHoliday { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Day { get; set; }
}

public class OvertimeCalculationResult
{
    public decimal OvertimeHours { get; set; }
    public OvertimeType OvertimeType { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal Multiplier { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal NightShiftAllowance { get; set; }
    public decimal TotalPay { get; set; }
}

public class MonthlyAttendanceSummary
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int TotalDays { get; set; }
    public int AttendanceDays { get; set; }
    public int LateDays { get; set; }
    public int EarlyLeaveDays { get; set; }
    public int AbsentDays { get; set; }
    public int LeaveDays { get; set; }
    public int OvertimeDays { get; set; }
    public decimal TotalWorkHours { get; set; }
    public decimal RegularHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal NightShiftHours { get; set; }
    public int TotalLateMinutes { get; set; }
    public int TotalEarlyLeaveMinutes { get; set; }
    public decimal AttendanceRate { get; set; }
}

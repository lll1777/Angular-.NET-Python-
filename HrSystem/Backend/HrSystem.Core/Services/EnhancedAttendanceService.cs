using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;
using Stateless;

namespace HrSystem.Core.Services;

public class EnhancedAttendanceService : IAttendanceService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly WorkHourCalculationService _workHourService;
    private readonly IDataPermissionService _permissionService;

    public EnhancedAttendanceService(
        IUnitOfWork unitOfWork,
        WorkHourCalculationService workHourService,
        IDataPermissionService permissionService)
    {
        _unitOfWork = unitOfWork;
        _workHourService = workHourService;
        _permissionService = permissionService;
    }

    public async Task<AttendanceRecord> ClockInAsync(
        Guid employeeId,
        DateTime clockInTime,
        string? location = null,
        CancellationToken cancellationToken = default)
    {
        var today = clockInTime.Date;
        
        var todayRecord = await GetOrCreateTodayRecordAsync(employeeId, today, cancellationToken);
        
        if (todayRecord.ClockInTime.HasValue)
        {
            throw new InvalidOperationException("今日已打卡，不能重复打卡");
        }

        var schedule = await GetEmployeeScheduleAsync(employeeId, today, cancellationToken);
        
        var stateMachine = new AttendanceStateMachine(todayRecord);
        
        var scheduledStartTime = schedule != null 
            ? TimeSpan.Parse(schedule.StartTime) 
            : new TimeSpan(9, 0, 0);

        stateMachine.ClockIn(clockInTime, scheduledStartTime);

        todayRecord.ClockInTime = clockInTime;
        todayRecord.ClockInLocation = location;
        todayRecord.ShiftType = schedule?.ShiftType ?? ShiftType.Morning;
        todayRecord.ScheduledStartTime = schedule?.StartTime ?? "09:00";
        todayRecord.ScheduledEndTime = schedule?.EndTime ?? "18:00";

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return todayRecord;
    }

    public async Task<AttendanceRecord> ClockOutAsync(
        Guid employeeId,
        DateTime clockOutTime,
        string? location = null,
        CancellationToken cancellationToken = default)
    {
        var todayRecords = await _unitOfWork.AttendanceRecords.FindAsync(
            r => r.EmployeeId == employeeId && 
                 !r.IsDeleted,
            cancellationToken);

        var todayRecord = todayRecords
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefault(r => r.ClockInTime.HasValue && !r.ClockOutTime.HasValue);

        if (todayRecord == null)
        {
            throw new InvalidOperationException("未找到有效的打卡记录，请先上班打卡");
        }

        var schedule = await GetEmployeeScheduleAsync(employeeId, todayRecord.Date, cancellationToken);
        
        var scheduledEndTime = schedule != null 
            ? TimeSpan.Parse(schedule.EndTime) 
            : new TimeSpan(18, 0, 0);

        todayRecord.ClockOutTime = clockOutTime;
        todayRecord.ClockOutLocation = location;

        var calculation = CalculateAndUpdateWorkHours(todayRecord, schedule);

        var stateMachine = new AttendanceStateMachine(todayRecord);
        stateMachine.ClockOut(clockOutTime, scheduledEndTime);

        todayRecord.WorkHours = calculation.TotalHours;
        todayRecord.RegularHours = calculation.RegularHours;
        todayRecord.OvertimeHours = calculation.OvertimeHours;
        todayRecord.NightShiftHours = calculation.NightShiftHours;
        todayRecord.LateMinutes = calculation.LateMinutes;
        todayRecord.EarlyLeaveMinutes = calculation.EarlyLeaveMinutes;
        todayRecord.HasCrossDay = calculation.HasCrossDay;
        todayRecord.HasCrossMonth = calculation.HasCrossMonth;
        todayRecord.CrossDayCount = calculation.CrossDayCount;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return todayRecord;
    }

    private async Task<AttendanceRecord> GetOrCreateTodayRecordAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var existingRecords = await _unitOfWork.AttendanceRecords.FindAsync(
            r => r.EmployeeId == employeeId && 
                 r.Date == date && 
                 !r.IsDeleted,
            cancellationToken);

        var existing = existingRecords.FirstOrDefault();
        if (existing != null)
        {
            return existing;
        }

        var newRecord = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            Date = date,
            Status = AttendanceStatus.Scheduled,
            ShiftType = ShiftType.Morning,
            ScheduledStartTime = "09:00",
            ScheduledEndTime = "18:00"
        };

        await _unitOfWork.AttendanceRecords.AddAsync(newRecord, cancellationToken);
        return newRecord;
    }

    private async Task<ShiftSchedule?> GetEmployeeScheduleAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var schedules = await _unitOfWork.ShiftSchedules.FindAsync(
            s => s.EmployeeId == employeeId && 
                 s.Date == date.Date && 
                 !s.IsDeleted,
            cancellationToken);

        return schedules.FirstOrDefault();
    }

    private WorkHourCalculationResult CalculateAndUpdateWorkHours(
        AttendanceRecord record,
        ShiftSchedule? schedule)
    {
        var holidays = GetHolidays(record.Date.Year);
        
        var calculation = _workHourService.CalculateWorkHours(record, schedule, holidays);
        
        if (calculation.HasCrossMonth && calculation.DailyBreakdown.Count > 0)
        {
            foreach (var breakdown in calculation.DailyBreakdown)
            {
                if (breakdown.Date.Month != record.Date.Month || breakdown.Date.Year != record.Date.Year)
                {
                    var crossMonthRecord = new AttendanceRecord
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = record.EmployeeId,
                        Date = breakdown.Date,
                        ClockInTime = breakdown.ClockInSegment,
                        ClockOutTime = breakdown.ClockOutSegment,
                        Status = AttendanceStatus.CheckedOut,
                        ShiftType = record.ShiftType,
                        ScheduledStartTime = record.ScheduledStartTime,
                        ScheduledEndTime = record.ScheduledEndTime,
                        WorkHours = breakdown.WorkHours,
                        NightShiftHours = breakdown.NightShiftHours,
                        HasCrossDay = true,
                        HasCrossMonth = true
                    };

                    _unitOfWork.AttendanceRecords.AddAsync(crossMonthRecord).Wait();
                }
            }
        }

        return calculation;
    }

    public async Task<MonthlyAttendanceSummary> GetMonthlyStatisticsAsync(
        List<Guid> employeeIds,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        var startDate = new DateTime(year, month, 1);
        var endDate = startDate.AddMonths(1).AddDays(-1);

        var records = await _unitOfWork.AttendanceRecords.FindAsync(
            r => employeeIds.Contains(r.EmployeeId) &&
                 r.Date >= startDate &&
                 r.Date <= endDate &&
                 !r.IsDeleted,
            cancellationToken);

        var schedules = await _unitOfWork.ShiftSchedules.FindAsync(
            s => employeeIds.Contains(s.EmployeeId) &&
                 s.Date >= startDate &&
                 s.Date <= endDate &&
                 !s.IsDeleted,
            cancellationToken);

        var holidays = GetHolidays(year);

        var summary = _workHourService.CalculateMonthlySummary(
            records.ToList(),
            year,
            month,
            schedules.ToList(),
            holidays);

        return summary;
    }

    public async Task<List<AttendanceRecord>> GetTodayRecordsAsync(
        List<Guid> employeeIds,
        CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;
        
        var records = await _unitOfWork.AttendanceRecords.FindAsync(
            r => employeeIds.Contains(r.EmployeeId) &&
                 r.Date == today &&
                 !r.IsDeleted,
            cancellationToken);

        return records.ToList();
    }

    public async Task<AttendanceRecord?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.AttendanceRecords.GetByIdAsync(id, cancellationToken);
    }

    public async Task<List<ShiftSchedule>> GenerateScheduleAsync(
        List<Guid> employeeIds,
        DateTime startDate,
        DateTime endDate,
        ShiftType shiftType,
        CancellationToken cancellationToken = default)
    {
        var schedules = new List<ShiftSchedule>();
        
        var (startTime, endTime) = GetShiftTimes(shiftType);

        for (var date = startDate.Date; date <= endDate.Date; date = date.AddDays(1))
        {
            if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
            {
                continue;
            }

            foreach (var employeeId in employeeIds)
            {
                var existingSchedules = await _unitOfWork.ShiftSchedules.FindAsync(
                    s => s.EmployeeId == employeeId && 
                         s.Date == date && 
                         !s.IsDeleted,
                    cancellationToken);

                if (existingSchedules.Any())
                {
                    continue;
                }

                var schedule = new ShiftSchedule
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    Date = date,
                    ShiftType = shiftType,
                    StartTime = startTime,
                    EndTime = endTime,
                    Status = "Active"
                };

                await _unitOfWork.ShiftSchedules.AddAsync(schedule, cancellationToken);
                schedules.Add(schedule);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return schedules;
    }

    public async Task<WorkHourCalculationResult> CalculateWorkHoursDetailedAsync(
        AttendanceRecord record,
        ShiftSchedule? schedule = null,
        CancellationToken cancellationToken = default)
    {
        var holidays = GetHolidays(record.Date.Year);
        return _workHourService.CalculateWorkHours(record, schedule, holidays);
    }

    public async Task<OvertimeCalculationResult> CalculateOvertimePayAsync(
        decimal overtimeHours,
        OvertimeType type,
        decimal hourlyRate,
        bool isNightShift = false,
        CancellationToken cancellationToken = default)
    {
        return _workHourService.CalculateOvertimePay(overtimeHours, type, hourlyRate, isNightShift);
    }

    private (string startTime, string endTime) GetShiftTimes(ShiftType shiftType)
    {
        return shiftType switch
        {
            ShiftType.Morning => ("09:00", "18:00"),
            ShiftType.Afternoon => ("14:00", "23:00"),
            ShiftType.Night => ("22:00", "07:00"),
            ShiftType.Flexible => ("00:00", "00:00"),
            _ => ("09:00", "18:00")
        };
    }

    private List<DateTime> GetHolidays(int year)
    {
        return new List<DateTime>
        {
            new(year, 1, 1),
            new(year, 1, 28),
            new(year, 1, 29),
            new(year, 1, 30),
            new(year, 1, 31),
            new(year, 2, 1),
            new(year, 2, 2),
            new(year, 4, 4),
            new(year, 4, 5),
            new(year, 4, 6),
            new(year, 5, 1),
            new(year, 5, 2),
            new(year, 5, 3),
            new(year, 5, 4),
            new(year, 5, 5),
            new(year, 10, 1),
            new(year, 10, 2),
            new(year, 10, 3),
            new(year, 10, 4),
            new(year, 10, 5),
            new(year, 10, 6),
            new(year, 10, 7),
        };
    }
}

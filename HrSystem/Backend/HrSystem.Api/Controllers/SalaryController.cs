using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;
using HrSystem.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;
    private readonly IDataPermissionService _permissionService;
    private readonly ICurrentUser _currentUser;

    public AttendanceController(
        IAttendanceService attendanceService,
        IDataPermissionService permissionService,
        ICurrentUser currentUser)
    {
        _attendanceService = attendanceService;
        _permissionService = permissionService;
        _currentUser = currentUser;
    }

    [HttpPost("clock-in")]
    public async Task<ActionResult<AttendanceRecord>> ClockIn(
        [FromQuery] Guid employeeId,
        [FromQuery] DateTime clockInTime,
        [FromQuery] string? location = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _permissionService.CanAccessEmployeeData(_currentUser.UserId, employeeId, "attendance:edit"))
        {
            return Forbid();
        }

        var result = await _attendanceService.ClockInAsync(employeeId, clockInTime, location, cancellationToken);
        return Ok(result);
    }

    [HttpPost("clock-out")]
    public async Task<ActionResult<AttendanceRecord>> ClockOut(
        [FromQuery] Guid employeeId,
        [FromQuery] DateTime clockOutTime,
        [FromQuery] string? location = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _permissionService.CanAccessEmployeeData(_currentUser.UserId, employeeId, "attendance:edit"))
        {
            return Forbid();
        }

        var result = await _attendanceService.ClockOutAsync(employeeId, clockOutTime, location, cancellationToken);
        return Ok(result);
    }

    [HttpGet("today")]
    public async Task<ActionResult<IEnumerable<AttendanceRecord>>> GetTodayRecords(
        [FromQuery] Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var accessibleEmployeeIds = await _permissionService.GetAccessibleEmployeeIds(
            _currentUser.UserId, "attendance:view", departmentId);

        var records = await _attendanceService.GetTodayRecordsAsync(accessibleEmployeeIds, cancellationToken);
        return Ok(records);
    }

    [HttpGet("statistics")]
    public async Task<ActionResult<AttendanceStatistics>> GetStatistics(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var accessibleEmployeeIds = await _permissionService.GetAccessibleEmployeeIds(
            _currentUser.UserId, "attendance:view", departmentId);

        var statistics = await _attendanceService.GetMonthlyStatisticsAsync(
            accessibleEmployeeIds, year, month, cancellationToken);
        return Ok(statistics);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AttendanceRecord>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var record = await _attendanceService.GetByIdAsync(id, cancellationToken);
        if (record == null)
        {
            return NotFound();
        }

        if (!await _permissionService.CanAccessEmployeeData(_currentUser.UserId, record.EmployeeId, "attendance:view"))
        {
            return Forbid();
        }

        return Ok(record);
    }

    [HttpPost("generate-schedule")]
    public async Task<ActionResult<IEnumerable<ShiftSchedule>>> GenerateSchedule(
        [FromBody] ScheduleGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _permissionService.HasPermission(_currentUser.UserId, "schedule:manage"))
        {
            return Forbid();
        }

        var schedules = await _attendanceService.GenerateScheduleAsync(
            request.EmployeeIds,
            request.StartDate,
            request.EndDate,
            request.ShiftType,
            cancellationToken);

        return Ok(schedules);
    }
}

public record ScheduleGenerationRequest(
    List<Guid> EmployeeIds,
    DateTime StartDate,
    DateTime EndDate,
    ShiftType ShiftType);

public interface ICurrentUser
{
    Guid UserId { get; }
    UserRole Role { get; }
    Guid? DepartmentId { get; }
}

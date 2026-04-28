using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;
using Stateless;

namespace HrSystem.Core.Services;

public class AttendanceStateMachine
{
    private readonly StateMachine<AttendanceStatus, AttendanceTrigger> _machine;
    private readonly AttendanceRecord _record;

    public AttendanceStateMachine(AttendanceRecord record)
    {
        _record = record;
        _machine = new StateMachine<AttendanceStatus, AttendanceTrigger>(
            () => record.Status,
            s => record.Status = s);

        ConfigureStateMachine();
    }

    private void ConfigureStateMachine()
    {
        _machine.Configure(AttendanceStatus.Scheduled)
            .Permit(AttendanceTrigger.ClockIn, AttendanceStatus.CheckedIn)
            .Permit(AttendanceTrigger.ApproveLeave, AttendanceStatus.Leave)
            .Permit(AttendanceTrigger.MarkAbsent, AttendanceStatus.Absent);

        _machine.Configure(AttendanceStatus.CheckedIn)
            .Permit(AttendanceTrigger.ClockOut, AttendanceStatus.CheckedOut)
            .Permit(AttendanceTrigger.MarkLate, AttendanceStatus.Late)
            .Permit(AttendanceTrigger.ApproveOvertime, AttendanceStatus.Overtime);

        _machine.Configure(AttendanceStatus.CheckedOut)
            .Permit(AttendanceTrigger.MarkEarlyLeave, AttendanceStatus.EarlyLeave);

        _machine.Configure(AttendanceStatus.Late)
            .Permit(AttendanceTrigger.ClockOut, AttendanceStatus.Late);

        _machine.Configure(AttendanceStatus.Leave)
            .Permit(AttendanceTrigger.Reset, AttendanceStatus.Scheduled)
            .Ignore(AttendanceTrigger.ClockIn);

        _machine.Configure(AttendanceStatus.Overtime)
            .Permit(AttendanceTrigger.ClockOut, AttendanceStatus.Overtime);

        _machine.Configure(AttendanceStatus.Absent)
            .Permit(AttendanceTrigger.Reset, AttendanceStatus.Scheduled);

        _machine.Configure(AttendanceStatus.EarlyLeave)
            .Permit(AttendanceTrigger.Reset, AttendanceStatus.Scheduled);
    }

    public void ClockIn(DateTime clockInTime, TimeSpan scheduledStartTime)
    {
        if (clockInTime > clockInTime.Date + scheduledStartTime.Add(Minutes: 15))
        {
            _machine.Fire(AttendanceTrigger.MarkLate);
        }
        else
        {
            _machine.Fire(AttendanceTrigger.ClockIn);
        }
    }

    public void ClockOut(DateTime clockOutTime, TimeSpan scheduledEndTime)
    {
        if (_record.Status == AttendanceStatus.CheckedIn && 
            clockOutTime < clockOutTime.Date + scheduledEndTime.Add(Minutes: -15))
        {
            _machine.Fire(AttendanceTrigger.MarkEarlyLeave);
        }
        else
        {
            _machine.Fire(AttendanceTrigger.ClockOut);
        }
    }

    public void ApproveLeave() => _machine.Fire(AttendanceTrigger.ApproveLeave);
    public void ApproveOvertime() => _machine.Fire(AttendanceTrigger.ApproveOvertime);
    public void MarkAbsent() => _machine.Fire(AttendanceTrigger.MarkAbsent);
    public void Reset() => _machine.Fire(AttendanceTrigger.Reset);

    public AttendanceStatus CurrentStatus => _machine.State;
    public bool CanFire(AttendanceTrigger trigger) => _machine.CanFire(trigger);
}

public enum AttendanceTrigger
{
    ClockIn,
    ClockOut,
    MarkLate,
    MarkEarlyLeave,
    ApproveLeave,
    ApproveOvertime,
    MarkAbsent,
    Reset
}

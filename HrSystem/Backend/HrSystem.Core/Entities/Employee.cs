using HrSystem.Core.Enums;

namespace HrSystem.Core.Entities;

public class Employee : BaseEntity
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? EnglishName { get; set; }
    public string Gender { get; set; } = string.Empty;
    public DateTime? BirthDate { get; set; }
    public string? IdCardNumber { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public DateTime HireDate { get; set; }
    public DateTime? ResignDate { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public string? Position { get; set; }
    public string? JobLevel { get; set; }
    public UserRole Role { get; set; } = UserRole.Employee;
    public Guid? ManagerId { get; set; }
    public Employee? Manager { get; set; }
    public ShiftType DefaultShiftType { get; set; } = ShiftType.Morning;
    public decimal BasicSalary { get; set; }
    public decimal HourlyRate { get; set; }
    public int AnnualLeaveEntitlement { get; set; } = 10;
    public int AnnualLeaveUsed { get; set; } = 0;
    public int PerformanceRating { get; set; } = 3;
    public string? AvatarUrl { get; set; }
    public string Status { get; set; } = "Active";
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    public ICollection<ShiftSchedule> ShiftSchedules { get; set; } = new List<ShiftSchedule>();
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
    public ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();
    public ICollection<SalaryRecord> SalaryRecords { get; set; } = new List<SalaryRecord>();
    public ICollection<AbnormalRecord> AbnormalRecords { get; set; } = new List<AbnormalRecord>();
}

using HrSystem.Core.Enums;

namespace HrSystem.Core.Entities;

public class AbnormalRecord : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public AbnormalType AbnormalType { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Details { get; set; }
    public bool IsHandled { get; set; }
    public DateTime? HandledAt { get; set; }
    public Guid? HandlerId { get; set; }
    public Employee? Handler { get; set; }
    public string? HandleRemark { get; set; }
    public double ConfidenceScore { get; set; }
    public string? Source { get; set; }
}

public class AttendanceRule : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string RuleType { get; set; } = string.Empty;
    public string Configuration { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
}

public class UserRoleMapping : BaseEntity
{
    public Guid UserId { get; set; }
    public UserRole Role { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? ExpiryDate { get; set; }
}

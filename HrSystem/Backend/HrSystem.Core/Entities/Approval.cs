using HrSystem.Core.Enums;

namespace HrSystem.Core.Entities;

public class ApprovalStep : BaseEntity
{
    public Guid RequestId { get; set; }
    public int StepOrder { get; set; }
    public Guid ApproverId { get; set; }
    public Employee Approver { get; set; } = null!;
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    public string? Comment { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public bool IsCurrent { get; set; }
}

public class ApprovalWorkflow : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
    public ICollection<WorkflowStep> Steps { get; set; } = new List<WorkflowStep>();
}

public class WorkflowStep : BaseEntity
{
    public Guid WorkflowId { get; set; }
    public int StepOrder { get; set; }
    public string ApproverRole { get; set; } = string.Empty;
    public Guid? ApproverId { get; set; }
    public Employee? Approver { get; set; }
    public string? Condition { get; set; }
    public int TimeoutHours { get; set; } = 48;
}

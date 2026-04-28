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
    public int Version { get; set; } = 1;
    public int ApprovalRound { get; set; } = 1;
    public Guid? PreviousStepId { get; set; }
    public bool IsSkipped { get; set; }
    public string? SkipReason { get; set; }
    public string? AdditionalApproversJson { get; set; }
    public string? ConditionsJson { get; set; }
    public string? StepName { get; set; }
    public int TimeoutHours { get; set; } = 48;
    public DateTime? Deadline { get; set; }
    public bool IsUrgent { get; set; }
    public int Priority { get; set; } = 5;
}

public class ApprovalHistory : BaseEntity
{
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public Guid ApproverId { get; set; }
    public string ApproverName { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public ApprovalStatus OldStatus { get; set; }
    public ApprovalStatus NewStatus { get; set; }
    public ApprovalAction Action { get; set; }
    public string? Comment { get; set; }
    public string? Reason { get; set; }
    public DateTime ActionTime { get; set; } = DateTime.UtcNow;
    public int ApprovalRound { get; set; } = 1;
    public int Version { get; set; } = 1;
    public string? ChangesJson { get; set; }
    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Location { get; set; }
}

public enum ApprovalAction
{
    Submit = 1,
    Approve = 2,
    Reject = 3,
    Cancel = 4,
    Resubmit = 5,
    Appeal = 6,
    Reset = 7,
    Skip = 8,
    Transfer = 9,
    Withdraw = 10
}

public class ApprovalFlowInstance : BaseEntity
{
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public int CurrentStepOrder { get; set; } = 1;
    public int TotalSteps { get; set; }
    public int ApprovalRound { get; set; } = 1;
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Draft;
    public Guid? CurrentApproverId { get; set; }
    public string? CurrentStepName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public DateTime? LastActivityTime { get; set; }
    public int Version { get; set; } = 1;
    public string? FlowDefinitionJson { get; set; }
    public string? DynamicStepsJson { get; set; }
    public string? ContextDataJson { get; set; }
    public bool IsParallel { get; set; }
    public string? ParallelConfigJson { get; set; }
}

public class ApprovalFlowDefinition : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public int Priority { get; set; } = 0;
    public string? ConditionExpression { get; set; }
    public string? StepsJson { get; set; }
    public string? VariablesJson { get; set; }
    public string? NotificationsJson { get; set; }
    public string? EscalationRulesJson { get; set; }
    public int TimeoutHours { get; set; } = 48;
    public bool AllowResubmit { get; set; } = true;
    public int MaxResubmitCount { get; set; } = 3;
    public bool AllowWithdraw { get; set; } = true;
    public int WithdrawValidHours { get; set; } = 24;
    public bool AllowTransfer { get; set; } = false;
}

public class ApprovalFlowStepDefinition : BaseEntity
{
    public Guid FlowDefinitionId { get; set; }
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public string StepType { get; set; } = "UserTask";
    public string ApproverType { get; set; } = "Role";
    public string? ApproverRole { get; set; }
    public Guid? ApproverUserId { get; set; }
    public string? ApproverExpression { get; set; }
    public string? ConditionExpression { get; set; }
    public bool IsOptional { get; set; }
    public bool AllowSkip { get; set; }
    public int TimeoutHours { get; set; } = 48;
    public bool IsUrgent { get; set; }
    public int Priority { get; set; } = 5;
    public string? FormDataJson { get; set; }
    public string? NotificationsJson { get; set; }
    public string? EscalationRulesJson { get; set; }
}

public class ApprovalTransfer : BaseEntity
{
    public Guid OriginalApproverId { get; set; }
    public Guid NewApproverId { get; set; }
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public string? Reason { get; set; }
    public DateTime TransferTime { get; set; } = DateTime.UtcNow;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsPermanent { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ApprovalWithdrawal : BaseEntity
{
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public Guid WithdrawerId { get; set; }
    public string? Reason { get; set; }
    public DateTime WithdrawTime { get; set; } = DateTime.UtcNow;
    public int ApprovalRound { get; set; }
    public ApprovalStatus StatusBeforeWithdraw { get; set; }
    public int StepBeforeWithdraw { get; set; }
    public bool AllowResubmitAfterWithdraw { get; set; } = true;
}

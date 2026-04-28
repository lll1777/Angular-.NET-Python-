using HrSystem.Core.Entities;
using HrSystem.Core.Enums;

namespace HrSystem.Core.Interfaces;

public interface IApprovalRequest
{
    Guid Id { get; set; }
    Guid EmployeeId { get; set; }
    ApprovalStatus Status { get; set; }
    string? RejectReason { get; set; }
    DateTime? SubmittedAt { get; set; }
    DateTime? ApprovedAt { get; set; }
    Guid? ApproverId { get; set; }
    ICollection<ApprovalStep> ApprovalSteps { get; set; }
    string RequestType { get; }
    string RequestTitle { get; }
}

public interface IApprovalService<T> where T : class, IApprovalRequest
{
    Task<T> SubmitAsync(T request, Guid employeeId, CancellationToken cancellationToken = default);
    Task<T> ApproveAsync(Guid requestId, Guid approverId, string? comment = null, CancellationToken cancellationToken = default);
    Task<T> RejectAsync(Guid requestId, Guid approverId, string? reason = null, CancellationToken cancellationToken = default);
    Task<T> ResubmitAsync(Guid requestId, Guid employeeId, CancellationToken cancellationToken = default);
    Task<T> ResubmitWithChangesAsync(Guid requestId, Guid employeeId, Action<T> updateAction, CancellationToken cancellationToken = default);
    Task<T> CancelAsync(Guid requestId, Guid employeeId, string? reason = null, CancellationToken cancellationToken = default);
    Task<T> WithdrawAsync(Guid requestId, Guid employeeId, string? reason = null, CancellationToken cancellationToken = default);
    Task<T> TransferAsync(Guid requestId, Guid fromApproverId, Guid toApproverId, string? reason = null, CancellationToken cancellationToken = default);
    Task<T> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default);
    Task<ApprovalProgressInfo> GetProgressAsync(Guid requestId, CancellationToken cancellationToken = default);
    Task<bool> CanApproveAsync(Guid requestId, Guid approverId, CancellationToken cancellationToken = default);
    Task<bool> CanRejectAsync(Guid requestId, Guid approverId, CancellationToken cancellationToken = default);
    Task<bool> CanResubmitAsync(Guid requestId, Guid employeeId, CancellationToken cancellationToken = default);
    Task<bool> CanCancelAsync(Guid requestId, Guid employeeId, CancellationToken cancellationToken = default);
    Task<bool> CanWithdrawAsync(Guid requestId, Guid employeeId, CancellationToken cancellationToken = default);
    Task<List<ApprovalHistory>> GetHistoryAsync(Guid requestId, CancellationToken cancellationToken = default);
    Task<List<T>> GetPendingByApproverAsync(Guid approverId, CancellationToken cancellationToken = default);
    Task<List<T>> GetSubmittedByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);
}

public class ApprovalProgressInfo
{
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public string RequestTitle { get; set; } = string.Empty;
    public ApprovalStatus Status { get; set; }
    public int TotalSteps { get; set; }
    public int CompletedSteps { get; set; }
    public int CurrentStepOrder { get; set; }
    public string? CurrentStepName { get; set; }
    public Guid? CurrentApproverId { get; set; }
    public string? CurrentApproverName { get; set; }
    public int ApprovalRound { get; set; }
    public int Version { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? LastActivityAt { get; set; }
    public DateTime? ExpectedDeadline { get; set; }
    public List<ApprovalStepInfo> Steps { get; set; } = new();
    public decimal ProgressPercentage => TotalSteps > 0 ? (decimal)CompletedSteps / TotalSteps * 100 : 0;
    public TimeSpan? ElapsedTime => LastActivityAt.HasValue && SubmittedAt.HasValue 
        ? LastActivityAt.Value - SubmittedAt.Value 
        : null;
    public TimeSpan? RemainingTime => ExpectedDeadline.HasValue && LastActivityAt.HasValue
        ? ExpectedDeadline.Value - LastActivityAt.Value
        : null;
}

public class ApprovalStepInfo
{
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public Guid ApproverId { get; set; }
    public string ApproverName { get; set; } = string.Empty;
    public ApprovalStatus Status { get; set; }
    public string? Comment { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsCompleted => Status == ApprovalStatus.Approved || Status == ApprovalStatus.Rejected;
    public bool IsPending => Status == ApprovalStatus.Pending;
    public int ApprovalRound { get; set; }
}

public interface IApprovalStateMachine
{
    ApprovalStatus CurrentStatus { get; }
    int CurrentStepOrder { get; }
    int TotalSteps { get; }
    int ApprovalRound { get; }

    bool CanSubmit();
    bool CanApprove();
    bool CanReject();
    bool CanResubmit();
    bool CanCancel();
    bool CanWithdraw();
    bool CanReset();

    void Submit();
    void Approve(Guid approverId, string? comment = null);
    void Reject(Guid approverId, string? reason = null);
    void Resubmit();
    void ResubmitFromStep(int stepOrder);
    void Cancel();
    void Withdraw();
    void Reset();
    void SkipCurrentStep(string? reason = null);

    ApprovalStep? GetCurrentStep();
    ApprovalStep? GetNextStep();
    List<ApprovalStep> GetPreviousSteps();
    List<ApprovalStep> GetAllSteps();
    void GoToStep(int stepOrder);
    void SetSteps(List<ApprovalStep> steps);
    void RefreshSteps();
}

public interface IApprovalHistoryService
{
    Task RecordHistoryAsync(
        Guid requestId,
        string requestType,
        Guid approverId,
        string approverName,
        ApprovalStatus oldStatus,
        ApprovalStatus newStatus,
        ApprovalAction action,
        int stepOrder,
        string stepName,
        int approvalRound,
        int version,
        string? comment = null,
        string? reason = null,
        string? changesJson = null,
        string? deviceInfo = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);

    Task<List<ApprovalHistory>> GetHistoryByRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task<List<ApprovalHistory>> GetHistoryByApproverAsync(
        Guid approverId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default);

    Task<List<ApprovalHistory>> GetHistoryByEmployeeAsync(
        Guid employeeId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default);
}

public interface IApprovalFlowService
{
    Task<List<ApprovalStep>> CreateApprovalStepsAsync<T>(
        T request,
        string requestType,
        CancellationToken cancellationToken = default) where T : IApprovalRequest;

    Task<ApprovalFlowDefinition?> GetFlowDefinitionAsync(
        string requestType,
        Guid? departmentId = null,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateFlowAsync(
        ApprovalFlowDefinition flow,
        Dictionary<string, object> context,
        CancellationToken cancellationToken = default);

    Task<Guid?> ResolveApproverAsync(
        string approverType,
        string? approverRole,
        Guid? approverUserId,
        string? approverExpression,
        Dictionary<string, object> context,
        CancellationToken cancellationToken = default);

    Task<bool> EvaluateConditionAsync(
        string? conditionExpression,
        Dictionary<string, object> context,
        CancellationToken cancellationToken = default);
}

public interface IApprovalNotificationService
{
    Task NotifyApproverAsync(
        Guid approverId,
        Guid requestId,
        string requestType,
        string requestTitle,
        int stepOrder,
        string stepName,
        bool isUrgent = false,
        CancellationToken cancellationToken = default);

    Task NotifySubmitterAsync(
        Guid submitterId,
        Guid requestId,
        string requestType,
        string requestTitle,
        ApprovalStatus status,
        string? comment = null,
        CancellationToken cancellationToken = default);

    Task NotifyEscalationAsync(
        Guid approverId,
        Guid requestId,
        string requestType,
        string requestTitle,
        int stepOrder,
        string escalationReason,
        CancellationToken cancellationToken = default);

    Task NotifyStepCompleteAsync(
        Guid nextApproverId,
        Guid requestId,
        string requestType,
        string requestTitle,
        int stepOrder,
        string stepName,
        CancellationToken cancellationToken = default);
}

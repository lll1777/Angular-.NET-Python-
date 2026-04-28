using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using Stateless;

namespace HrSystem.Core.Services;

public class ApprovalStateMachine
{
    private readonly StateMachine<ApprovalStatus, ApprovalTrigger> _machine;
    private readonly LeaveRequest? _leaveRequest;
    private readonly OvertimeRequest? _overtimeRequest;
    private readonly List<ApprovalStep> _approvalSteps;
    private readonly object _request;

    public ApprovalStateMachine(LeaveRequest request, List<ApprovalStep> steps)
    {
        _leaveRequest = request;
        _approvalSteps = steps;
        _request = request;

        _machine = new StateMachine<ApprovalStatus, ApprovalTrigger>(
            () => request.Status,
            s => request.Status = s);

        ConfigureStateMachine();
    }

    public ApprovalStateMachine(OvertimeRequest request, List<ApprovalStep> steps)
    {
        _overtimeRequest = request;
        _approvalSteps = steps;
        _request = request;

        _machine = new StateMachine<ApprovalStatus, ApprovalTrigger>(
            () => request.Status,
            s => request.Status = s);

        ConfigureStateMachine();
    }

    private void ConfigureStateMachine()
    {
        _machine.Configure(ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Submit, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled);

        _machine.Configure(ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Approve, ApprovalStatus.Approved)
            .Permit(ApprovalTrigger.Reject, ApprovalStatus.Rejected)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled)
            .OnEntry(OnEnterPending)
            .OnExit(OnExitPending);

        _machine.Configure(ApprovalStatus.Approved)
            .Permit(ApprovalTrigger.Reset, ApprovalStatus.Draft)
            .OnEntry(OnApproved);

        _machine.Configure(ApprovalStatus.Rejected)
            .Permit(ApprovalTrigger.Resubmit, ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Appeal, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled)
            .OnEntry(OnRejected);

        _machine.Configure(ApprovalStatus.Cancelled)
            .Permit(ApprovalTrigger.Reset, ApprovalStatus.Draft);

        _machine.OnUnhandledTrigger((state, trigger) =>
        {
            throw new InvalidOperationException(
                $"无法在状态 '{state}' 下执行操作 '{trigger}'。" +
                $"当前状态不支持此操作，请检查流程状态。");
        });
    }

    private void OnEnterPending()
    {
        if (_leaveRequest != null)
        {
            _leaveRequest.SubmittedAt = DateTime.UtcNow;
        }
        else if (_overtimeRequest != null)
        {
            _overtimeRequest.SubmittedAt = DateTime.UtcNow;
        }

        ResetAllStepsToPending();
        MarkFirstStepAsCurrent();
    }

    private void OnExitPending()
    {
    }

    private void OnApproved()
    {
        if (_leaveRequest != null)
        {
            _leaveRequest.ApprovedAt = DateTime.UtcNow;
        }
        else if (_overtimeRequest != null)
        {
            _overtimeRequest.ApprovedAt = DateTime.UtcNow;
        }

        MarkAllStepsAsComplete(ApprovalStatus.Approved);
    }

    private void OnRejected()
    {
        MarkCurrentStepAsRejected();
    }

    public void Submit()
    {
        if (!_machine.CanFire(ApprovalTrigger.Submit))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许提交操作。");
        }

        _machine.Fire(ApprovalTrigger.Submit);
    }

    public void Approve(Guid approverId, string? comment = null)
    {
        if (!_machine.CanFire(ApprovalTrigger.Approve))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许审批操作。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        if (currentStep.ApproverId != approverId)
        {
            throw new InvalidOperationException("您不是当前步骤的审批人。");
        }

        currentStep.Status = ApprovalStatus.Approved;
        currentStep.Comment = comment;
        currentStep.ProcessedAt = DateTime.UtcNow;
        currentStep.IsCurrent = false;

        var nextStep = GetNextStep();
        if (nextStep != null)
        {
            nextStep.IsCurrent = true;
        }
        else
        {
            _machine.Fire(ApprovalTrigger.Approve);
        }
    }

    public void Reject(Guid approverId, string? reason = null)
    {
        if (!_machine.CanFire(ApprovalTrigger.Reject))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许驳回操作。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        if (currentStep.ApproverId != approverId)
        {
            throw new InvalidOperationException("您不是当前步骤的审批人。");
        }

        currentStep.Status = ApprovalStatus.Rejected;
        currentStep.Comment = reason;
        currentStep.ProcessedAt = DateTime.UtcNow;
        currentStep.IsCurrent = false;

        if (_leaveRequest != null)
        {
            _leaveRequest.RejectReason = reason;
        }
        else if (_overtimeRequest != null)
        {
            _overtimeRequest.RejectReason = reason;
        }

        _machine.Fire(ApprovalTrigger.Reject);
    }

    public void Cancel()
    {
        if (!_machine.CanFire(ApprovalTrigger.Cancel))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许取消操作。");
        }

        _machine.Fire(ApprovalTrigger.Cancel);
    }

    public void Resubmit()
    {
        if (!_machine.CanFire(ApprovalTrigger.Resubmit))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许重新提交操作。");
        }

        ResetAllStepsToPending();
        
        if (_leaveRequest != null)
        {
            _leaveRequest.RejectReason = null;
        }
        else if (_overtimeRequest != null)
        {
            _overtimeRequest.RejectReason = null;
        }

        _machine.Fire(ApprovalTrigger.Resubmit);
    }

    public void Appeal(string? reason = null)
    {
        if (!_machine.CanFire(ApprovalTrigger.Appeal))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许申诉操作。");
        }

        ResetAllStepsToPending();
        
        _machine.Fire(ApprovalTrigger.Appeal);
    }

    public void Reset()
    {
        if (!_machine.CanFire(ApprovalTrigger.Reset))
        {
            throw new InvalidOperationException($"当前状态 '{CurrentStatus}' 不允许重置操作。");
        }

        ResetAllStepsToPending();
        
        _machine.Fire(ApprovalTrigger.Reset);
    }

    public ApprovalStatus CurrentStatus => _machine.State;
    public bool CanFire(ApprovalTrigger trigger) => _machine.CanFire(trigger);
    public string GetAllowedTriggersInfo() => string.Join(", ", _machine.PermittedTriggers);

    public ApprovalStep? GetCurrentStep()
    {
        return _approvalSteps.FirstOrDefault(s => s.IsCurrent);
    }

    public ApprovalStep? GetNextStep()
    {
        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            return _approvalSteps
                .OrderBy(s => s.StepOrder)
                .FirstOrDefault();
        }

        return _approvalSteps
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault(s => s.StepOrder > currentStep.StepOrder);
    }

    public List<ApprovalStep> GetPreviousSteps()
    {
        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            return new List<ApprovalStep>();
        }

        return _approvalSteps
            .Where(s => s.StepOrder < currentStep.StepOrder)
            .OrderBy(s => s.StepOrder)
            .ToList();
    }

    private void ResetAllStepsToPending()
    {
        foreach (var step in _approvalSteps)
        {
            step.Status = ApprovalStatus.Pending;
            step.IsCurrent = false;
            step.Comment = null;
            step.ProcessedAt = null;
        }
    }

    private void MarkFirstStepAsCurrent()
    {
        var firstStep = _approvalSteps
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault();

        if (firstStep != null)
        {
            firstStep.IsCurrent = true;
        }
    }

    private void MarkCurrentStepAsRejected()
    {
        var currentStep = GetCurrentStep();
        if (currentStep != null)
        {
            currentStep.Status = ApprovalStatus.Rejected;
            currentStep.IsCurrent = false;
        }
    }

    private void MarkAllStepsAsComplete(ApprovalStatus status)
    {
        foreach (var step in _approvalSteps)
        {
            if (step.Status == ApprovalStatus.Pending)
            {
                step.Status = status;
            }
            step.IsCurrent = false;
        }
    }

    public bool CanApprove(Guid approverId)
    {
        if (CurrentStatus != ApprovalStatus.Pending)
            return false;

        var currentStep = GetCurrentStep();
        return currentStep != null && currentStep.ApproverId == approverId;
    }

    public bool CanReject(Guid approverId)
    {
        return CanApprove(approverId);
    }

    public bool IsRejectedAndCanResubmit()
    {
        return CurrentStatus == ApprovalStatus.Rejected;
    }

    public bool IsPending()
    {
        return CurrentStatus == ApprovalStatus.Pending;
    }

    public bool IsApproved()
    {
        return CurrentStatus == ApprovalStatus.Approved;
    }

    public bool IsRejected()
    {
        return CurrentStatus == ApprovalStatus.Rejected;
    }

    public bool IsDraft()
    {
        return CurrentStatus == ApprovalStatus.Draft;
    }

    public int GetCurrentStepOrder()
    {
        var currentStep = GetCurrentStep();
        return currentStep?.StepOrder ?? 0;
    }

    public int GetTotalSteps()
    {
        return _approvalSteps.Count;
    }

    public string GetApprovalProgress()
    {
        var completedSteps = _approvalSteps.Count(s => 
            s.Status == ApprovalStatus.Approved || 
            s.Status == ApprovalStatus.Rejected);
        
        return $"{completedSteps}/{_approvalSteps.Count}";
    }
}

public enum ApprovalTrigger
{
    Submit,
    Approve,
    Reject,
    Cancel,
    Resubmit,
    Appeal,
    Reset
}

public class ApprovalWorkflowService
{
    public List<ApprovalStep> CreateLeaveApprovalSteps(
        Guid requestId,
        Guid employeeId,
        Guid? teamLeaderId,
        Guid? departmentManagerId,
        int leaveDays)
    {
        var steps = new List<ApprovalStep>();
        var stepOrder = 1;

        if (teamLeaderId.HasValue && teamLeaderId != employeeId)
        {
            steps.Add(new ApprovalStep
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                StepOrder = stepOrder++,
                ApproverId = teamLeaderId.Value,
                Status = ApprovalStatus.Pending,
                IsCurrent = false
            });
        }

        if (departmentManagerId.HasValue && 
            departmentManagerId != employeeId && 
            departmentManagerId != teamLeaderId)
        {
            steps.Add(new ApprovalStep
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                StepOrder = stepOrder++,
                ApproverId = departmentManagerId.Value,
                Status = ApprovalStatus.Pending,
                IsCurrent = false
            });
        }

        if (steps.Count == 0)
        {
            if (teamLeaderId.HasValue)
            {
                steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    RequestId = requestId,
                    StepOrder = 1,
                    ApproverId = teamLeaderId.Value,
                    Status = ApprovalStatus.Pending,
                    IsCurrent = false
                });
            }
            else if (departmentManagerId.HasValue)
            {
                steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    RequestId = requestId,
                    StepOrder = 1,
                    ApproverId = departmentManagerId.Value,
                    Status = ApprovalStatus.Pending,
                    IsCurrent = false
                });
            }
        }

        if (leaveDays > 5)
        {
            var lastStep = steps.OrderByDescending(s => s.StepOrder).FirstOrDefault();
            if (lastStep != null)
            {
                steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    RequestId = requestId,
                    StepOrder = lastStep.StepOrder + 1,
                    ApproverId = lastStep.ApproverId,
                    Status = ApprovalStatus.Pending,
                    IsCurrent = false
                });
            }
        }

        return steps;
    }

    public List<ApprovalStep> CreateOvertimeApprovalSteps(
        Guid requestId,
        Guid employeeId,
        Guid? teamLeaderId,
        Guid? departmentManagerId,
        decimal overtimeHours,
        OvertimeType overtimeType)
    {
        var steps = new List<ApprovalStep>();
        var stepOrder = 1;

        if (teamLeaderId.HasValue && teamLeaderId != employeeId)
        {
            steps.Add(new ApprovalStep
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                StepOrder = stepOrder++,
                ApproverId = teamLeaderId.Value,
                Status = ApprovalStatus.Pending,
                IsCurrent = false
            });
        }

        if (overtimeHours > 4 || overtimeType == OvertimeType.Holiday)
        {
            if (departmentManagerId.HasValue && 
                departmentManagerId != employeeId && 
                departmentManagerId != teamLeaderId)
            {
                steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    RequestId = requestId,
                    StepOrder = stepOrder++,
                    ApproverId = departmentManagerId.Value,
                    Status = ApprovalStatus.Pending,
                    IsCurrent = false
                });
            }
        }

        if (steps.Count == 0)
        {
            if (teamLeaderId.HasValue)
            {
                steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    RequestId = requestId,
                    StepOrder = 1,
                    ApproverId = teamLeaderId.Value,
                    Status = ApprovalStatus.Pending,
                    IsCurrent = false
                });
            }
        }

        return steps;
    }

    public void ResetStepsForResubmit(List<ApprovalStep> steps)
    {
        foreach (var step in steps)
        {
            step.Status = ApprovalStatus.Pending;
            step.IsCurrent = false;
            step.Comment = null;
            step.ProcessedAt = null;
        }

        var firstStep = steps.OrderBy(s => s.StepOrder).FirstOrDefault();
        if (firstStep != null)
        {
            firstStep.IsCurrent = true;
        }
    }
}

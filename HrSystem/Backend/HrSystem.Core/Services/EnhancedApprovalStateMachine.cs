using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;
using Stateless;

namespace HrSystem.Core.Services;

public class EnhancedApprovalStateMachine : IApprovalStateMachine
{
    private readonly StateMachine<ApprovalStatus, ApprovalTrigger> _machine;
    private readonly List<ApprovalStep> _steps;
    private readonly IApprovalRequest _request;
    private int _approvalRound = 1;
    private int _version = 1;
    private readonly IApprovalHistoryService? _historyService;
    private readonly IApprovalNotificationService? _notificationService;
    private readonly string _requestType;

    public EnhancedApprovalStateMachine(
        IApprovalRequest request,
        List<ApprovalStep> steps,
        string requestType,
        IApprovalHistoryService? historyService = null,
        IApprovalNotificationService? notificationService = null)
    {
        _request = request;
        _steps = steps;
        _requestType = requestType;
        _historyService = historyService;
        _notificationService = notificationService;

        _approvalRound = steps.Count > 0 ? steps.Max(s => s.ApprovalRound) : 1;
        _version = steps.Count > 0 ? steps.Max(s => s.Version) : 1;

        _machine = new StateMachine<ApprovalStatus, ApprovalTrigger>(
            () => request.Status,
            s => request.Status = s);

        ConfigureStateMachine();
    }

    private void ConfigureStateMachine()
    {
        _machine.Configure(ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Submit, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled)
            .OnEntry(OnEnterDraft)
            .OnExit(OnExitDraft);

        _machine.Configure(ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Approve, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Reject, ApprovalStatus.Rejected)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled)
            .Permit(ApprovalTrigger.Withdraw, ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Skip, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Transfer, ApprovalStatus.Pending)
            .OnEntryFromAsync(ApprovalTrigger.Submit, OnEnterPendingAfterSubmit)
            .OnEntryFromAsync(ApprovalTrigger.Resubmit, OnEnterPendingAfterResubmit)
            .OnEntryFromAsync(ApprovalTrigger.Skip, OnEnterPendingAfterSkip)
            .OnEntryFromAsync(ApprovalTrigger.Transfer, OnEnterPendingAfterTransfer)
            .OnExit(OnExitPending);

        _machine.Configure(ApprovalStatus.Approved)
            .Permit(ApprovalTrigger.Reset, ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Appeal, ApprovalStatus.Pending)
            .OnEntryAsync(OnEnterApproved);

        _machine.Configure(ApprovalStatus.Rejected)
            .Permit(ApprovalTrigger.Resubmit, ApprovalStatus.Pending)
            .Permit(ApprovalTrigger.Reset, ApprovalStatus.Draft)
            .Permit(ApprovalTrigger.Cancel, ApprovalStatus.Cancelled)
            .Permit(ApprovalTrigger.Appeal, ApprovalStatus.Pending)
            .OnEntryAsync(OnEnterRejected);

        _machine.Configure(ApprovalStatus.Cancelled)
            .Permit(ApprovalTrigger.Reset, ApprovalStatus.Draft)
            .OnEntryAsync(OnEnterCancelled);

        _machine.OnUnhandledTrigger((state, trigger) =>
        {
            throw new InvalidOperationException(
                $"无法在状态 '{state}' 下执行操作 '{trigger}'。" +
                $"当前状态不支持此操作。" +
                $"状态 '{state}' 支持的操作: {string.Join(", ", _machine.GetPermittedTriggers(state))}");
        });
    }

    #region 状态进入/退出事件处理

    private void OnEnterDraft()
    {
        _request.SubmittedAt = null;
        _request.ApprovedAt = null;
        _request.ApproverId = null;
        _request.RejectReason = null;
    }

    private void OnExitDraft()
    {
    }

    private async Task OnEnterPendingAfterSubmit()
    {
        _request.SubmittedAt = DateTime.UtcNow;
        _approvalRound = 1;
        _version = 1;

        ResetStepsForNewRound();

        var currentStep = GetCurrentStep();
        if (currentStep != null)
        {
            _request.ApproverId = currentStep.ApproverId;
        }

        await RecordHistoryAsync(
            ApprovalAction.Submit,
            ApprovalStatus.Draft,
            ApprovalStatus.Pending,
            "提交申请");

        if (currentStep != null && _notificationService != null)
        {
            await _notificationService.NotifyApproverAsync(
                currentStep.ApproverId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                currentStep.StepOrder,
                currentStep.StepName ?? $"第{currentStep.StepOrder}步审批");
        }
    }

    private async Task OnEnterPendingAfterResubmit()
    {
        _approvalRound++;
        _version++;

        ResetStepsForNewRound();

        var currentStep = GetCurrentStep();
        if (currentStep != null)
        {
            _request.ApproverId = currentStep.ApproverId;
        }

        _request.RejectReason = null;
        _request.SubmittedAt = DateTime.UtcNow;

        await RecordHistoryAsync(
            ApprovalAction.Resubmit,
            ApprovalStatus.Rejected,
            ApprovalStatus.Pending,
            $"第{_approvalRound}轮重新提交");

        if (currentStep != null && _notificationService != null)
        {
            await _notificationService.NotifyApproverAsync(
                currentStep.ApproverId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                currentStep.StepOrder,
                currentStep.StepName ?? $"第{currentStep.StepOrder}步审批",
                isUrgent: true);
        }
    }

    private async Task OnEnterPendingAfterSkip()
    {
        var currentStep = GetCurrentStep();
        if (currentStep != null)
        {
            _request.ApproverId = currentStep.ApproverId;
        }

        await RecordHistoryAsync(
            ApprovalAction.Skip,
            ApprovalStatus.Pending,
            ApprovalStatus.Pending,
            "跳过审批步骤");

        if (currentStep != null && _notificationService != null)
        {
            await _notificationService.NotifyStepCompleteAsync(
                currentStep.ApproverId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                currentStep.StepOrder,
                currentStep.StepName ?? $"第{currentStep.StepOrder}步审批");
        }
    }

    private async Task OnEnterPendingAfterTransfer()
    {
        var currentStep = GetCurrentStep();
        if (currentStep != null)
        {
            _request.ApproverId = currentStep.ApproverId;
        }

        await RecordHistoryAsync(
            ApprovalAction.Transfer,
            ApprovalStatus.Pending,
            ApprovalStatus.Pending,
            "转签审批");

        if (currentStep != null && _notificationService != null)
        {
            await _notificationService.NotifyApproverAsync(
                currentStep.ApproverId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                currentStep.StepOrder,
                currentStep.StepName ?? $"第{currentStep.StepOrder}步审批",
                isUrgent: true);
        }
    }

    private void OnExitPending()
    {
    }

    private async Task OnEnterApproved()
    {
        _request.ApprovedAt = DateTime.UtcNow;

        MarkAllStepsAsComplete(ApprovalStatus.Approved);

        await RecordHistoryAsync(
            ApprovalAction.Approve,
            ApprovalStatus.Pending,
            ApprovalStatus.Approved,
            "申请已通过");

        if (_notificationService != null)
        {
            await _notificationService.NotifySubmitterAsync(
                _request.EmployeeId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                ApprovalStatus.Approved,
                "申请已通过所有审批");
        }
    }

    private async Task OnEnterRejected()
    {
        await RecordHistoryAsync(
            ApprovalAction.Reject,
            ApprovalStatus.Pending,
            ApprovalStatus.Rejected,
            $"申请被驳回，原因: {_request.RejectReason ?? "未说明"}");

        if (_notificationService != null)
        {
            await _notificationService.NotifySubmitterAsync(
                _request.EmployeeId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                ApprovalStatus.Rejected,
                _request.RejectReason);
        }
    }

    private async Task OnEnterCancelled()
    {
        MarkAllStepsAsComplete(ApprovalStatus.Cancelled);

        await RecordHistoryAsync(
            ApprovalAction.Cancel,
            _machine.State,
            ApprovalStatus.Cancelled,
            "申请已取消");

        if (_notificationService != null)
        {
            await _notificationService.NotifySubmitterAsync(
                _request.EmployeeId,
                _request.Id,
                _requestType,
                _request.RequestTitle,
                ApprovalStatus.Cancelled,
                "申请已被取消");
        }
    }

    #endregion

    #region 公共操作方法

    public void Submit()
    {
        if (!CanSubmit())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许提交操作。" +
                $"只有草稿状态可以提交。");
        }

        _machine.Fire(ApprovalTrigger.Submit);
    }

    public void Approve(Guid approverId, string? comment = null)
    {
        if (!CanApprove())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许审批操作。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        if (currentStep.ApproverId != approverId)
        {
            throw new InvalidOperationException(
                $"您不是当前步骤的审批人。" +
                $"当前审批人是: {currentStep.ApproverId}");
        }

        currentStep.Status = ApprovalStatus.Approved;
        currentStep.Comment = comment;
        currentStep.ProcessedAt = DateTime.UtcNow;
        currentStep.IsCurrent = false;

        var nextStep = GetNextStep();
        if (nextStep != null)
        {
            nextStep.IsCurrent = true;
            nextStep.ApprovalRound = _approvalRound;
            nextStep.Version = _version;
            _request.ApproverId = nextStep.ApproverId;

            _machine.Fire(ApprovalTrigger.Skip);
        }
        else
        {
            _machine.Fire(ApprovalTrigger.Approve);
        }
    }

    public void Reject(Guid approverId, string? reason = null)
    {
        if (!CanReject())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许驳回操作。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        if (currentStep.ApproverId != approverId)
        {
            throw new InvalidOperationException(
                $"您不是当前步骤的审批人。" +
                $"当前审批人是: {currentStep.ApproverId}");
        }

        currentStep.Status = ApprovalStatus.Rejected;
        currentStep.Comment = reason;
        currentStep.ProcessedAt = DateTime.UtcNow;
        currentStep.IsCurrent = false;

        _request.RejectReason = reason;

        _machine.Fire(ApprovalTrigger.Reject);
    }

    public void Resubmit()
    {
        if (!CanResubmit())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许重新提交操作。" +
                $"只有驳回状态可以重新提交。");
        }

        _machine.Fire(ApprovalTrigger.Resubmit);
    }

    public void ResubmitFromStep(int stepOrder)
    {
        if (!CanResubmit())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许重新提交操作。");
        }

        var targetStep = _steps.FirstOrDefault(s => s.StepOrder == stepOrder);
        if (targetStep == null)
        {
            throw new InvalidOperationException($"未找到步骤序号为 {stepOrder} 的审批步骤。");
        }

        GoToStep(stepOrder);

        _machine.Fire(ApprovalTrigger.Resubmit);
    }

    public void Cancel()
    {
        if (!CanCancel())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许取消操作。");
        }

        _machine.Fire(ApprovalTrigger.Cancel);
    }

    public void Withdraw()
    {
        if (!CanWithdraw())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许撤回操作。");
        }

        _machine.Fire(ApprovalTrigger.Withdraw);
    }

    public void Reset()
    {
        if (!CanReset())
        {
            throw new InvalidOperationException(
                $"当前状态 '{CurrentStatus}' 不允许重置操作。");
        }

        _approvalRound = 1;
        _version = 1;
        ResetStepsForNewRound();

        _machine.Fire(ApprovalTrigger.Reset);
    }

    public void SkipCurrentStep(string? reason = null)
    {
        if (CurrentStatus != ApprovalStatus.Pending)
        {
            throw new InvalidOperationException("只有待审批状态可以跳过步骤。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        currentStep.IsSkipped = true;
        currentStep.SkipReason = reason;
        currentStep.Status = ApprovalStatus.Approved;
        currentStep.Comment = reason ?? "系统自动跳过";
        currentStep.ProcessedAt = DateTime.UtcNow;
        currentStep.IsCurrent = false;

        var nextStep = GetNextStep();
        if (nextStep != null)
        {
            nextStep.IsCurrent = true;
            _request.ApproverId = nextStep.ApproverId;

            _machine.Fire(ApprovalTrigger.Skip);
        }
        else
        {
            _machine.Fire(ApprovalTrigger.Approve);
        }
    }

    public void Transfer(Guid fromApproverId, Guid toApproverId, string? reason = null)
    {
        if (CurrentStatus != ApprovalStatus.Pending)
        {
            throw new InvalidOperationException("只有待审批状态可以转签。");
        }

        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤。");
        }

        if (currentStep.ApproverId != fromApproverId)
        {
            throw new InvalidOperationException("只有当前审批人可以转签。");
        }

        currentStep.ApproverId = toApproverId;
        currentStep.IsCurrent = true;
        _request.ApproverId = toApproverId;

        _machine.Fire(ApprovalTrigger.Transfer);
    }

    #endregion

    #region 辅助方法

    public ApprovalStep? GetCurrentStep()
    {
        return _steps.FirstOrDefault(s => s.IsCurrent && s.ApprovalRound == _approvalRound);
    }

    public ApprovalStep? GetNextStep()
    {
        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            return _steps
                .OrderBy(s => s.StepOrder)
                .FirstOrDefault(s => s.ApprovalRound == _approvalRound && s.Status == ApprovalStatus.Pending);
        }

        return _steps
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault(s => s.StepOrder > currentStep.StepOrder && 
                                s.ApprovalRound == _approvalRound && 
                                s.Status == ApprovalStatus.Pending);
    }

    public List<ApprovalStep> GetPreviousSteps()
    {
        var currentStep = GetCurrentStep();
        if (currentStep == null)
        {
            return new List<ApprovalStep>();
        }

        return _steps
            .Where(s => s.StepOrder < currentStep.StepOrder && s.ApprovalRound == _approvalRound)
            .OrderBy(s => s.StepOrder)
            .ToList();
    }

    public List<ApprovalStep> GetAllSteps()
    {
        return _steps
            .Where(s => s.ApprovalRound == _approvalRound)
            .OrderBy(s => s.StepOrder)
            .ToList();
    }

    public void GoToStep(int stepOrder)
    {
        var targetStep = _steps.FirstOrDefault(s => s.StepOrder == stepOrder && s.ApprovalRound == _approvalRound);
        if (targetStep == null)
        {
            throw new InvalidOperationException($"未找到步骤序号为 {stepOrder} 的审批步骤。");
        }

        foreach (var step in _steps.Where(s => s.ApprovalRound == _approvalRound))
        {
            if (step.StepOrder < stepOrder)
            {
                step.Status = ApprovalStatus.Approved;
                step.IsCurrent = false;
            }
            else if (step.StepOrder == stepOrder)
            {
                step.Status = ApprovalStatus.Pending;
                step.IsCurrent = true;
            }
            else
            {
                step.Status = ApprovalStatus.Pending;
                step.IsCurrent = false;
            }
        }
    }

    public void SetSteps(List<ApprovalStep> steps)
    {
        _steps.Clear();
        _steps.AddRange(steps);
    }

    public void RefreshSteps()
    {
        _approvalRound = _steps.Count > 0 ? _steps.Max(s => s.ApprovalRound) : 1;
        _version = _steps.Count > 0 ? _steps.Max(s => s.Version) : 1;
    }

    private void ResetStepsForNewRound()
    {
        foreach (var step in _steps)
        {
            if (step.ApprovalRound < _approvalRound)
            {
                step.IsCurrent = false;
                continue;
            }

            step.Status = ApprovalStatus.Pending;
            step.IsCurrent = false;
            step.Comment = null;
            step.ProcessedAt = null;
            step.ApprovalRound = _approvalRound;
            step.Version = _version;
            step.IsSkipped = false;
            step.SkipReason = null;
        }

        var firstStep = _steps
            .Where(s => s.ApprovalRound == _approvalRound)
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault();

        if (firstStep != null)
        {
            firstStep.IsCurrent = true;
        }
    }

    private void MarkAllStepsAsComplete(ApprovalStatus status)
    {
        foreach (var step in _steps.Where(s => s.ApprovalRound == _approvalRound))
        {
            if (step.Status == ApprovalStatus.Pending)
            {
                step.Status = status;
            }
            step.IsCurrent = false;
        }
    }

    private Task RecordHistoryAsync(
        ApprovalAction action,
        ApprovalStatus oldStatus,
        ApprovalStatus newStatus,
        string? comment = null)
    {
        if (_historyService == null)
        {
            return Task.CompletedTask;
        }

        var currentStep = GetCurrentStep();
        return _historyService.RecordHistoryAsync(
            _request.Id,
            _requestType,
            currentStep?.ApproverId ?? _request.EmployeeId,
            currentStep?.Approver?.Name ?? "System",
            oldStatus,
            newStatus,
            action,
            currentStep?.StepOrder ?? 0,
            currentStep?.StepName ?? $"第{currentStep?.StepOrder ?? 0}步",
            _approvalRound,
            _version,
            comment,
            _request.RejectReason);
    }

    #endregion

    #region 状态检查方法

    public ApprovalStatus CurrentStatus => _machine.State;
    public int CurrentStepOrder => GetCurrentStep()?.StepOrder ?? 0;
    public int TotalSteps => _steps.Count(s => s.ApprovalRound == _approvalRound);
    public int ApprovalRound => _approvalRound;

    public bool CanSubmit()
    {
        return _machine.CanFire(ApprovalTrigger.Submit);
    }

    public bool CanApprove()
    {
        return _machine.CanFire(ApprovalTrigger.Approve) && CurrentStatus == ApprovalStatus.Pending;
    }

    public bool CanReject()
    {
        return _machine.CanFire(ApprovalTrigger.Reject) && CurrentStatus == ApprovalStatus.Pending;
    }

    public bool CanResubmit()
    {
        return _machine.CanFire(ApprovalTrigger.Resubmit);
    }

    public bool CanCancel()
    {
        return _machine.CanFire(ApprovalTrigger.Cancel);
    }

    public bool CanWithdraw()
    {
        return _machine.CanFire(ApprovalTrigger.Withdraw);
    }

    public bool CanReset()
    {
        return _machine.CanFire(ApprovalTrigger.Reset);
    }

    #endregion
}

public enum ApprovalTrigger
{
    Submit,
    Approve,
    Reject,
    Cancel,
    Resubmit,
    Appeal,
    Reset,
    Skip,
    Transfer,
    Withdraw
}

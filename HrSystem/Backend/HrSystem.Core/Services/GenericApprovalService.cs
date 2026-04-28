using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;

namespace HrSystem.Core.Services;

public class GenericApprovalService<T> : IApprovalService<T> where T : class, IApprovalRequest
{
    protected readonly IUnitOfWork _unitOfWork;
    protected readonly ApprovalWorkflowService _workflowService;
    protected readonly IDataPermissionService _permissionService;
    protected readonly IApprovalHistoryService? _historyService;
    protected readonly IApprovalNotificationService? _notificationService;

    public GenericApprovalService(
        IUnitOfWork unitOfWork,
        ApprovalWorkflowService workflowService,
        IDataPermissionService permissionService,
        IApprovalHistoryService? historyService = null,
        IApprovalNotificationService? notificationService = null)
    {
        _unitOfWork = unitOfWork;
        _workflowService = workflowService;
        _permissionService = permissionService;
        _historyService = historyService;
        _notificationService = notificationService;
    }

    public virtual async Task<T> SubmitAsync(T request, Guid employeeId, CancellationToken cancellationToken = default)
    {
        if (request.EmployeeId != employeeId)
        {
            throw new UnauthorizedAccessException("您没有权限提交此申请");
        }

        if (request.Status != ApprovalStatus.Draft)
        {
            throw new InvalidOperationException(
                $"只有草稿状态可以提交。当前状态: {request.Status}");
        }

        var steps = await CreateApprovalStepsAsync(request, cancellationToken);

        foreach (var step in steps)
        {
            await _unitOfWork.ApprovalSteps.AddAsync(step, cancellationToken);
            request.ApprovalSteps.Add(step);
        }

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Submit();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> ApproveAsync(
        Guid requestId,
        Guid approverId,
        string? comment = null,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (!await CanApproveAsync(requestId, approverId, cancellationToken))
        {
            throw new UnauthorizedAccessException("您没有权限审批此申请");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Approve(approverId, comment);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> RejectAsync(
        Guid requestId,
        Guid approverId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (!await CanRejectAsync(requestId, approverId, cancellationToken))
        {
            throw new UnauthorizedAccessException("您没有权限驳回此申请");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Reject(approverId, reason);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> ResubmitAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (request.EmployeeId != employeeId)
        {
            throw new UnauthorizedAccessException("您没有权限重新提交此申请");
        }

        if (!await CanResubmitAsync(requestId, employeeId, cancellationToken))
        {
            throw new InvalidOperationException(
                $"当前状态不允许重新提交。当前状态: {request.Status}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var maxApprovalRound = steps.Count > 0 ? steps.Max(s => s.ApprovalRound) : 1;

        var newSteps = CloneStepsForNewRound(steps, maxApprovalRound + 1);
        foreach (var step in newSteps)
        {
            await _unitOfWork.ApprovalSteps.AddAsync(step, cancellationToken);
            request.ApprovalSteps.Add(step);
        }

        var stateMachine = CreateStateMachine(request, newSteps);
        stateMachine.Resubmit();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> ResubmitWithChangesAsync(
        Guid requestId,
        Guid employeeId,
        Action<T> updateAction,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (request.EmployeeId != employeeId)
        {
            throw new UnauthorizedAccessException("您没有权限重新提交此申请");
        }

        updateAction(request);

        return await ResubmitAsync(requestId, employeeId, cancellationToken);
    }

    public virtual async Task<T> CancelAsync(
        Guid requestId,
        Guid employeeId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (request.EmployeeId != employeeId && 
            !await _permissionService.HasPermission(employeeId, "approval:admin"))
        {
            throw new UnauthorizedAccessException("您没有权限取消此申请");
        }

        if (!await CanCancelAsync(requestId, employeeId, cancellationToken))
        {
            throw new InvalidOperationException(
                $"当前状态不允许取消。当前状态: {request.Status}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Cancel();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> WithdrawAsync(
        Guid requestId,
        Guid employeeId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        if (request.EmployeeId != employeeId)
        {
            throw new UnauthorizedAccessException("您没有权限撤回此申请");
        }

        if (!await CanWithdrawAsync(requestId, employeeId, cancellationToken))
        {
            throw new InvalidOperationException(
                $"当前状态不允许撤回。当前状态: {request.Status}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Withdraw();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> TransferAsync(
        Guid requestId,
        Guid fromApproverId,
        Guid toApproverId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var currentStep = steps.FirstOrDefault(s => s.IsCurrent);
        if (currentStep == null)
        {
            throw new InvalidOperationException("没有找到当前待处理的审批步骤");
        }

        if (currentStep.ApproverId != fromApproverId)
        {
            throw new UnauthorizedAccessException("您不是当前步骤的审批人，无法转签");
        }

        var stateMachine = CreateStateMachine(request, steps);
        stateMachine.Transfer(fromApproverId, toApproverId, reason);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public virtual async Task<T> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var repository = GetRepository();
        var request = await repository.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }
        return request;
    }

    public virtual async Task<ApprovalProgressInfo> GetProgressAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = CreateStateMachine(request, steps);

        var currentStep = stateMachine.GetCurrentStep();
        var allSteps = stateMachine.GetAllSteps();
        var maxApprovalRound = steps.Count > 0 ? steps.Max(s => s.ApprovalRound) : 1;

        var progress = new ApprovalProgressInfo
        {
            RequestId = requestId,
            RequestType = request.RequestType,
            RequestTitle = request.RequestTitle,
            Status = request.Status,
            TotalSteps = stateMachine.TotalSteps,
            CompletedSteps = allSteps.Count(s => s.Status == ApprovalStatus.Approved || s.Status == ApprovalStatus.Rejected),
            CurrentStepOrder = stateMachine.CurrentStepOrder,
            CurrentStepName = currentStep?.StepName,
            CurrentApproverId = currentStep?.ApproverId,
            ApprovalRound = maxApprovalRound,
            Version = steps.Count > 0 ? steps.Max(s => s.Version) : 1,
            SubmittedAt = request.SubmittedAt,
            LastActivityAt = steps
                .Where(s => s.ProcessedAt.HasValue)
                .OrderByDescending(s => s.ProcessedAt)
                .FirstOrDefault()?.ProcessedAt,
            Steps = allSteps.Select(s => new ApprovalStepInfo
            {
                StepOrder = s.StepOrder,
                StepName = s.StepName ?? $"第{s.StepOrder}步",
                ApproverId = s.ApproverId,
                ApproverName = s.Approver?.Name ?? "",
                Status = s.Status,
                Comment = s.Comment,
                ProcessedAt = s.ProcessedAt,
                IsCurrent = s.IsCurrent,
                ApprovalRound = s.ApprovalRound
            }).ToList()
        };

        return progress;
    }

    public virtual async Task<bool> CanApproveAsync(
        Guid requestId,
        Guid approverId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null || request.Status != ApprovalStatus.Pending)
        {
            return false;
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var currentStep = steps.FirstOrDefault(s => s.IsCurrent);
        return currentStep != null && currentStep.ApproverId == approverId;
    }

    public virtual async Task<bool> CanRejectAsync(
        Guid requestId,
        Guid approverId,
        CancellationToken cancellationToken = default)
    {
        return await CanApproveAsync(requestId, approverId, cancellationToken);
    }

    public virtual async Task<bool> CanResubmitAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            return false;
        }

        if (request.EmployeeId != employeeId)
        {
            return false;
        }

        return request.Status == ApprovalStatus.Rejected;
    }

    public virtual async Task<bool> CanCancelAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            return false;
        }

        if (request.EmployeeId != employeeId && 
            !await _permissionService.HasPermission(employeeId, "approval:admin"))
        {
            return false;
        }

        return request.Status == ApprovalStatus.Draft || request.Status == ApprovalStatus.Pending;
    }

    public virtual async Task<bool> CanWithdrawAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            return false;
        }

        if (request.EmployeeId != employeeId)
        {
            return false;
        }

        return request.Status == ApprovalStatus.Pending;
    }

    public virtual async Task<List<ApprovalHistory>> GetHistoryAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (_historyService == null)
        {
            return new List<ApprovalHistory>();
        }

        return await _historyService.GetHistoryByRequestAsync(requestId, cancellationToken);
    }

    public virtual async Task<List<T>> GetPendingByApproverAsync(
        Guid approverId,
        CancellationToken cancellationToken = default)
    {
        var repository = GetRepository();
        var allRequests = await repository.GetAllAsync(cancellationToken);

        var pendingRequests = new List<T>();
        foreach (var request in allRequests)
        {
            if (request.Status != ApprovalStatus.Pending)
                continue;

            var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
                s => s.RequestId == request.Id && !s.IsDeleted,
                cancellationToken)).ToList();

            var currentStep = steps.FirstOrDefault(s => s.IsCurrent);
            if (currentStep != null && currentStep.ApproverId == approverId)
            {
                pendingRequests.Add(request);
            }
        }

        return pendingRequests;
    }

    public virtual async Task<List<T>> GetSubmittedByEmployeeAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var repository = GetRepository();
        var allRequests = await repository.GetAllAsync(cancellationToken);

        return allRequests
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.CreatedAt)
            .ToList();
    }

    #region 辅助方法

    protected virtual IRepository<T> GetRepository()
    {
        if (typeof(T) == typeof(LeaveRequest))
        {
            return (IRepository<T>)_unitOfWork.LeaveRequests;
        }
        if (typeof(T) == typeof(OvertimeRequest))
        {
            return (IRepository<T>)_unitOfWork.OvertimeRequests;
        }

        throw new InvalidOperationException($"不支持的审批类型: {typeof(T).Name}");
    }

    protected virtual async Task<List<ApprovalStep>> CreateApprovalStepsAsync(
        T request,
        CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(request.EmployeeId, cancellationToken);
        if (employee == null)
        {
            throw new KeyNotFoundException($"未找到员工 {request.EmployeeId}");
        }

        var (teamLeaderId, deptManagerId) = await GetApproversAsync(employee, cancellationToken);

        if (request is LeaveRequest leaveRequest)
        {
            return _workflowService.CreateLeaveApprovalSteps(
                request.Id,
                employee.Id,
                teamLeaderId,
                deptManagerId,
                (int)leaveRequest.Days);
        }

        if (request is OvertimeRequest overtimeRequest)
        {
            return _workflowService.CreateOvertimeApprovalSteps(
                request.Id,
                employee.Id,
                teamLeaderId,
                deptManagerId,
                overtimeRequest.Hours,
                overtimeRequest.OvertimeType);
        }

        return new List<ApprovalStep>();
    }

    protected virtual async Task<(Guid? TeamLeaderId, Guid? DepartmentManagerId)> GetApproversAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        Guid? teamLeaderId = null;
        Guid? deptManagerId = null;

        if (employee.ManagerId.HasValue)
        {
            var manager = await _unitOfWork.Employees.GetByIdAsync(employee.ManagerId.Value, cancellationToken);
            if (manager != null)
            {
                if (manager.Role == UserRole.TeamLeader)
                {
                    teamLeaderId = manager.Id;
                }
                else if (manager.Role == UserRole.DepartmentManager)
                {
                    deptManagerId = manager.Id;
                }
            }
        }

        if (employee.DepartmentId.HasValue)
        {
            var department = await _unitOfWork.Departments.GetByIdAsync(employee.DepartmentId.Value, cancellationToken);
            if (department != null && department.ManagerId.HasValue)
            {
                deptManagerId = department.ManagerId;
            }
        }

        return (teamLeaderId, deptManagerId);
    }

    protected virtual EnhancedApprovalStateMachine CreateStateMachine(
        T request,
        List<ApprovalStep> steps)
    {
        return new EnhancedApprovalStateMachine(
            request,
            steps,
            request.RequestType,
            _historyService,
            _notificationService);
    }

    protected virtual List<ApprovalStep> CloneStepsForNewRound(
        List<ApprovalStep> existingSteps,
        int newApprovalRound)
    {
        var maxStepOrder = existingSteps.Count > 0 ? existingSteps.Max(s => s.StepOrder) : 0;
        var lastRound = existingSteps.Count > 0 ? existingSteps.Max(s => s.ApprovalRound) : 1;

        var lastRoundSteps = existingSteps
            .Where(s => s.ApprovalRound == lastRound)
            .OrderBy(s => s.StepOrder)
            .ToList();

        var newSteps = new List<ApprovalStep>();
        foreach (var step in lastRoundSteps)
        {
            newSteps.Add(new ApprovalStep
            {
                Id = Guid.NewGuid(),
                RequestId = step.RequestId,
                StepOrder = step.StepOrder,
                ApproverId = step.ApproverId,
                Status = ApprovalStatus.Pending,
                IsCurrent = step.StepOrder == 1,
                ApprovalRound = newApprovalRound,
                Version = step.Version + 1,
                StepName = step.StepName,
                TimeoutHours = step.TimeoutHours
            });
        }

        return newSteps;
    }

    #endregion
}

public class LeaveApprovalService : GenericApprovalService<LeaveRequest>
{
    private readonly IAttendanceService _attendanceService;

    public LeaveApprovalService(
        IUnitOfWork unitOfWork,
        ApprovalWorkflowService workflowService,
        IDataPermissionService permissionService,
        IAttendanceService attendanceService,
        IApprovalHistoryService? historyService = null,
        IApprovalNotificationService? notificationService = null)
        : base(unitOfWork, workflowService, permissionService, historyService, notificationService)
    {
        _attendanceService = attendanceService;
    }

    public override async Task<LeaveRequest> ApproveAsync(
        Guid requestId,
        Guid approverId,
        string? comment = null,
        CancellationToken cancellationToken = default)
    {
        var request = await base.ApproveAsync(requestId, approverId, comment, cancellationToken);

        if (request.Status == ApprovalStatus.Approved)
        {
            await UpdateAttendanceForApprovedLeaveAsync(request, cancellationToken);
        }

        return request;
    }

    private async Task UpdateAttendanceForApprovedLeaveAsync(
        LeaveRequest request,
        CancellationToken cancellationToken)
    {
        for (var date = request.StartDate.Date; date <= request.EndDate.Date; date = date.AddDays(1))
        {
            var existingRecords = await _unitOfWork.AttendanceRecords.FindAsync(
                r => r.EmployeeId == request.EmployeeId &&
                     r.Date == date &&
                     !r.IsDeleted,
                cancellationToken);

            var existing = existingRecords.FirstOrDefault();

            if (existing != null)
            {
                var stateMachine = new AttendanceStateMachine(existing);
                if (stateMachine.CanFire(AttendanceTrigger.ApproveLeave))
                {
                    stateMachine.ApproveLeave();
                }
            }
            else
            {
                var newRecord = new AttendanceRecord
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = request.EmployeeId,
                    Date = date,
                    Status = AttendanceStatus.Leave,
                    ShiftType = ShiftType.Morning,
                    ScheduledStartTime = "09:00",
                    ScheduledEndTime = "18:00"
                };

                await _unitOfWork.AttendanceRecords.AddAsync(newRecord, cancellationToken);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public class OvertimeApprovalService : GenericApprovalService<OvertimeRequest>
{
    public OvertimeApprovalService(
        IUnitOfWork unitOfWork,
        ApprovalWorkflowService workflowService,
        IDataPermissionService permissionService,
        IApprovalHistoryService? historyService = null,
        IApprovalNotificationService? notificationService = null)
        : base(unitOfWork, workflowService, permissionService, historyService, notificationService)
    {
    }
}

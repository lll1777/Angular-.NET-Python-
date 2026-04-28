using HrSystem.Core.Entities;
using HrSystem.Core.Enums;
using HrSystem.Core.Interfaces;

namespace HrSystem.Core.Services;

public class EnhancedApprovalService : IApprovalService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly IDataPermissionService _permissionService;

    public EnhancedApprovalService(
        IUnitOfWork unitOfWork,
        ApprovalWorkflowService workflowService,
        IDataPermissionService permissionService)
    {
        _unitOfWork = unitOfWork;
        _workflowService = workflowService;
        _permissionService = permissionService;
    }

    public async Task<LeaveRequest> SubmitLeaveRequestAsync(
        LeaveRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Status != ApprovalStatus.Draft)
        {
            throw new InvalidOperationException("只有草稿状态的申请可以提交");
        }

        var employee = await _unitOfWork.Employees.GetByIdAsync(request.EmployeeId, cancellationToken);
        if (employee == null)
        {
            throw new KeyNotFoundException($"未找到员工 {request.EmployeeId}");
        }

        var (teamLeaderId, deptManagerId) = await GetApproversAsync(employee, cancellationToken);

        var steps = _workflowService.CreateLeaveApprovalSteps(
            request.Id,
            employee.Id,
            teamLeaderId,
            deptManagerId,
            (int)request.Days);

        foreach (var step in steps)
        {
            await _unitOfWork.ApprovalSteps.AddAsync(step, cancellationToken);
            request.ApprovalSteps.Add(step);
        }

        var stateMachine = new ApprovalStateMachine(request, steps);
        stateMachine.Submit();

        if (steps.Count > 0)
        {
            request.ApproverId = steps[0].ApproverId;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<OvertimeRequest> SubmitOvertimeRequestAsync(
        OvertimeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Status != ApprovalStatus.Draft)
        {
            throw new InvalidOperationException("只有草稿状态的申请可以提交");
        }

        var employee = await _unitOfWork.Employees.GetByIdAsync(request.EmployeeId, cancellationToken);
        if (employee == null)
        {
            throw new KeyNotFoundException($"未找到员工 {request.EmployeeId}");
        }

        var (teamLeaderId, deptManagerId) = await GetApproversAsync(employee, cancellationToken);

        var steps = _workflowService.CreateOvertimeApprovalSteps(
            request.Id,
            employee.Id,
            teamLeaderId,
            deptManagerId,
            request.Hours,
            request.OvertimeType);

        foreach (var step in steps)
        {
            await _unitOfWork.ApprovalSteps.AddAsync(step, cancellationToken);
            request.ApprovalSteps.Add(step);
        }

        var stateMachine = new ApprovalStateMachine(request, steps);
        stateMachine.Submit();

        if (steps.Count > 0)
        {
            request.ApproverId = steps[0].ApproverId;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<LeaveRequest> ApproveLeaveRequestAsync(
        Guid requestId,
        Guid approverId,
        string? comment = null,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.LeaveRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到请假申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = new ApprovalStateMachine(request, steps);

        if (!stateMachine.CanApprove(approverId))
        {
            var currentStep = stateMachine.GetCurrentStep();
            if (currentStep == null)
            {
                throw new InvalidOperationException("当前没有待处理的审批步骤");
            }
            throw new InvalidOperationException(
                $"您没有此审批权限。当前步骤审批人是 {currentStep.ApproverId}");
        }

        stateMachine.Approve(approverId, comment);

        if (request.Status == ApprovalStatus.Approved)
        {
            await UpdateAttendanceForApprovedLeaveAsync(request, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<OvertimeRequest> ApproveOvertimeRequestAsync(
        Guid requestId,
        Guid approverId,
        string? comment = null,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.OvertimeRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到加班申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = new ApprovalStateMachine(request, steps);

        if (!stateMachine.CanApprove(approverId))
        {
            var currentStep = stateMachine.GetCurrentStep();
            if (currentStep == null)
            {
                throw new InvalidOperationException("当前没有待处理的审批步骤");
            }
            throw new InvalidOperationException(
                $"您没有此审批权限。当前步骤审批人是 {currentStep.ApproverId}");
        }

        stateMachine.Approve(approverId, comment);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<LeaveRequest> RejectLeaveRequestAsync(
        Guid requestId,
        Guid approverId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.LeaveRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到请假申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = new ApprovalStateMachine(request, steps);

        if (!stateMachine.CanReject(approverId))
        {
            var currentStep = stateMachine.GetCurrentStep();
            if (currentStep == null)
            {
                throw new InvalidOperationException("当前没有待处理的审批步骤");
            }
            throw new InvalidOperationException(
                $"您没有此驳回权限。当前步骤审批人是 {currentStep.ApproverId}");
        }

        stateMachine.Reject(approverId, reason);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<OvertimeRequest> RejectOvertimeRequestAsync(
        Guid requestId,
        Guid approverId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.OvertimeRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到加班申请 {requestId}");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = new ApprovalStateMachine(request, steps);

        if (!stateMachine.CanReject(approverId))
        {
            var currentStep = stateMachine.GetCurrentStep();
            if (currentStep == null)
            {
                throw new InvalidOperationException("当前没有待处理的审批步骤");
            }
            throw new InvalidOperationException(
                $"您没有此驳回权限。当前步骤审批人是 {currentStep.ApproverId}");
        }

        stateMachine.Reject(approverId, reason);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<LeaveRequest> ResubmitLeaveRequestAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.LeaveRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到请假申请 {requestId}");
        }

        if (request.EmployeeId != employeeId)
        {
            throw new InvalidOperationException("只能重新提交自己的申请");
        }

        if (request.Status != ApprovalStatus.Rejected)
        {
            throw new InvalidOperationException("只有被驳回的申请可以重新提交");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        _workflowService.ResetStepsForResubmit(steps);

        var stateMachine = new ApprovalStateMachine(request, steps);
        stateMachine.Resubmit();

        if (steps.Count > 0)
        {
            request.ApproverId = steps[0].ApproverId;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<OvertimeRequest> ResubmitOvertimeRequestAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.OvertimeRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到加班申请 {requestId}");
        }

        if (request.EmployeeId != employeeId)
        {
            throw new InvalidOperationException("只能重新提交自己的申请");
        }

        if (request.Status != ApprovalStatus.Rejected)
        {
            throw new InvalidOperationException("只有被驳回的申请可以重新提交");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        _workflowService.ResetStepsForResubmit(steps);

        var stateMachine = new ApprovalStateMachine(request, steps);
        stateMachine.Resubmit();

        if (steps.Count > 0)
        {
            request.ApproverId = steps[0].ApproverId;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<LeaveRequest> CancelLeaveRequestAsync(
        Guid requestId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.LeaveRequests.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"未找到请假申请 {requestId}");
        }

        if (request.EmployeeId != employeeId && 
            !await _permissionService.HasPermission(employeeId, "approval:admin"))
        {
            throw new InvalidOperationException("没有权限取消此申请");
        }

        if (request.Status != ApprovalStatus.Draft && 
            request.Status != ApprovalStatus.Pending)
        {
            throw new InvalidOperationException("只能取消草稿或待审批的申请");
        }

        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var stateMachine = new ApprovalStateMachine(request, steps);
        stateMachine.Cancel();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return request;
    }

    public async Task<ApprovalProgress> GetApprovalProgressAsync(
        Guid requestId,
        string requestType,
        CancellationToken cancellationToken = default)
    {
        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken))
            .OrderBy(s => s.StepOrder)
            .ToList();

        var currentStep = steps.FirstOrDefault(s => s.IsCurrent);
        var completedSteps = steps.Where(s => 
            s.Status == ApprovalStatus.Approved || 
            s.Status == ApprovalStatus.Rejected).ToList();
        var pendingSteps = steps.Where(s => s.Status == ApprovalStatus.Pending).ToList();

        var progress = new ApprovalProgress
        {
            RequestId = requestId,
            RequestType = requestType,
            TotalSteps = steps.Count,
            CompletedSteps = completedSteps.Count,
            PendingSteps = pendingSteps.Count,
            CurrentStepOrder = currentStep?.StepOrder ?? 0,
            Steps = steps.Select(s => new ApprovalStepInfo
            {
                StepOrder = s.StepOrder,
                ApproverId = s.ApproverId,
                Status = s.Status,
                Comment = s.Comment,
                ProcessedAt = s.ProcessedAt,
                IsCurrent = s.IsCurrent
            }).ToList(),
            ProgressPercentage = steps.Count > 0 
                ? (decimal)completedSteps.Count / steps.Count * 100 
                : 0
        };

        return progress;
    }

    public async Task<bool> CanApproveAsync(
        Guid requestId,
        Guid approverId,
        string requestType,
        CancellationToken cancellationToken = default)
    {
        var steps = (await _unitOfWork.ApprovalSteps.FindAsync(
            s => s.RequestId == requestId && !s.IsDeleted,
            cancellationToken)).ToList();

        var currentStep = steps.FirstOrDefault(s => s.IsCurrent && s.Status == ApprovalStatus.Pending);
        
        return currentStep != null && currentStep.ApproverId == approverId;
    }

    private async Task<(Guid? TeamLeaderId, Guid? DepartmentManagerId)> GetApproversAsync(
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
    }
}

public class ApprovalProgress
{
    public Guid RequestId { get; set; }
    public string RequestType { get; set; } = string.Empty;
    public int TotalSteps { get; set; }
    public int CompletedSteps { get; set; }
    public int PendingSteps { get; set; }
    public int CurrentStepOrder { get; set; }
    public List<ApprovalStepInfo> Steps { get; set; } = new();
    public decimal ProgressPercentage { get; set; }
}

public class ApprovalStepInfo
{
    public int StepOrder { get; set; }
    public Guid ApproverId { get; set; }
    public ApprovalStatus Status { get; set; }
    public string? Comment { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public bool IsCurrent { get; set; }
}

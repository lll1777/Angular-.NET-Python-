using HrSystem.Core.Entities;
using HrSystem.Core.Interfaces;
using HrSystem.Infrastructure.Data;

namespace HrSystem.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IRepository<Employee>? _employees;
    private IRepository<Department>? _departments;
    private IRepository<AttendanceRecord>? _attendanceRecords;
    private IRepository<ShiftSchedule>? _shiftSchedules;
    private IRepository<LeaveRequest>? _leaveRequests;
    private IRepository<OvertimeRequest>? _overtimeRequests;
    private IRepository<ApprovalStep>? _approvalSteps;
    private IRepository<ApprovalWorkflow>? _approvalWorkflows;
    private IRepository<WorkflowStep>? _workflowSteps;
    private IRepository<SalaryRecord>? _salaryRecords;
    private IRepository<SalaryFormula>? _salaryFormulas;
    private IRepository<SalaryItem>? _salaryItems;
    private IRepository<AbnormalRecord>? _abnormalRecords;
    private IRepository<AttendanceRule>? _attendanceRules;
    private IRepository<UserRoleMapping>? _userRoleMappings;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public IRepository<Employee> Employees => _employees ??= new Repository<Employee>(_context);
    public IRepository<Department> Departments => _departments ??= new Repository<Department>(_context);
    public IRepository<AttendanceRecord> AttendanceRecords => _attendanceRecords ??= new Repository<AttendanceRecord>(_context);
    public IRepository<ShiftSchedule> ShiftSchedules => _shiftSchedules ??= new Repository<ShiftSchedule>(_context);
    public IRepository<LeaveRequest> LeaveRequests => _leaveRequests ??= new Repository<LeaveRequest>(_context);
    public IRepository<OvertimeRequest> OvertimeRequests => _overtimeRequests ??= new Repository<OvertimeRequest>(_context);
    public IRepository<ApprovalStep> ApprovalSteps => _approvalSteps ??= new Repository<ApprovalStep>(_context);
    public IRepository<ApprovalWorkflow> ApprovalWorkflows => _approvalWorkflows ??= new Repository<ApprovalWorkflow>(_context);
    public IRepository<WorkflowStep> WorkflowSteps => _workflowSteps ??= new Repository<WorkflowStep>(_context);
    public IRepository<SalaryRecord> SalaryRecords => _salaryRecords ??= new Repository<SalaryRecord>(_context);
    public IRepository<SalaryFormula> SalaryFormulas => _salaryFormulas ??= new Repository<SalaryFormula>(_context);
    public IRepository<SalaryItem> SalaryItems => _salaryItems ??= new Repository<SalaryItem>(_context);
    public IRepository<AbnormalRecord> AbnormalRecords => _abnormalRecords ??= new Repository<AbnormalRecord>(_context);
    public IRepository<AttendanceRule> AttendanceRules => _attendanceRules ??= new Repository<AttendanceRule>(_context);
    public IRepository<UserRoleMapping> UserRoleMappings => _userRoleMappings ??= new Repository<UserRoleMapping>(_context);

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.CommitTransactionAsync(cancellationToken);
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.RollbackTransactionAsync(cancellationToken);
    }

    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}

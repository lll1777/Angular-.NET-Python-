using HrSystem.Core.Entities;

namespace HrSystem.Core.Interfaces;

public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> FindAsync(Func<T, bool> predicate, CancellationToken cancellationToken = default);
    Task<T> AddAsync(T entity, CancellationToken cancellationToken = default);
    Task<T> UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWork : IDisposable
{
    IRepository<Employee> Employees { get; }
    IRepository<Department> Departments { get; }
    IRepository<AttendanceRecord> AttendanceRecords { get; }
    IRepository<ShiftSchedule> ShiftSchedules { get; }
    IRepository<LeaveRequest> LeaveRequests { get; }
    IRepository<OvertimeRequest> OvertimeRequests { get; }
    IRepository<ApprovalStep> ApprovalSteps { get; }
    IRepository<ApprovalWorkflow> ApprovalWorkflows { get; }
    IRepository<WorkflowStep> WorkflowSteps { get; }
    IRepository<SalaryRecord> SalaryRecords { get; }
    IRepository<SalaryFormula> SalaryFormulas { get; }
    IRepository<SalaryItem> SalaryItems { get; }
    IRepository<AbnormalRecord> AbnormalRecords { get; }
    IRepository<AttendanceRule> AttendanceRules { get; }
    IRepository<UserRoleMapping> UserRoleMappings { get; }
    
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}

using HrSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Employee> Employees { get; set; }
    public DbSet<Department> Departments { get; set; }
    public DbSet<AttendanceRecord> AttendanceRecords { get; set; }
    public DbSet<ShiftSchedule> ShiftSchedules { get; set; }
    public DbSet<LeaveRequest> LeaveRequests { get; set; }
    public DbSet<OvertimeRequest> OvertimeRequests { get; set; }
    public DbSet<ApprovalStep> ApprovalSteps { get; set; }
    public DbSet<ApprovalWorkflow> ApprovalWorkflows { get; set; }
    public DbSet<WorkflowStep> WorkflowSteps { get; set; }
    public DbSet<SalaryRecord> SalaryRecords { get; set; }
    public DbSet<SalaryFormula> SalaryFormulas { get; set; }
    public DbSet<SalaryItem> SalaryItems { get; set; }
    public DbSet<AbnormalRecord> AbnormalRecords { get; set; }
    public DbSet<AttendanceRule> AttendanceRules { get; set; }
    public DbSet<UserRoleMapping> UserRoleMappings { get; set; }

    public DbSet<ApprovalHistory> ApprovalHistories { get; set; }
    public DbSet<ApprovalFlowInstance> ApprovalFlowInstances { get; set; }
    public DbSet<ApprovalFlowDefinition> ApprovalFlowDefinitions { get; set; }
    public DbSet<ApprovalFlowStepDefinition> ApprovalFlowStepDefinitions { get; set; }
    public DbSet<ApprovalTransfer> ApprovalTransfers { get; set; }
    public DbSet<ApprovalWithdrawal> ApprovalWithdrawals { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>()
            .HasOne(e => e.Department)
            .WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId);

        modelBuilder.Entity<Employee>()
            .HasOne(e => e.Manager)
            .WithMany()
            .HasForeignKey(e => e.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<AttendanceRecord>()
            .HasOne(a => a.Employee)
            .WithMany(e => e.AttendanceRecords)
            .HasForeignKey(a => a.EmployeeId);

        modelBuilder.Entity<ShiftSchedule>()
            .HasOne(s => s.Employee)
            .WithMany(e => e.ShiftSchedules)
            .HasForeignKey(s => s.EmployeeId);

        modelBuilder.Entity<LeaveRequest>()
            .HasOne(l => l.Employee)
            .WithMany(e => e.LeaveRequests)
            .HasForeignKey(l => l.EmployeeId);

        modelBuilder.Entity<LeaveRequest>()
            .HasOne(l => l.Approver)
            .WithMany()
            .HasForeignKey(l => l.ApproverId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OvertimeRequest>()
            .HasOne(o => o.Employee)
            .WithMany(e => e.OvertimeRequests)
            .HasForeignKey(o => o.EmployeeId);

        modelBuilder.Entity<OvertimeRequest>()
            .HasOne(o => o.Approver)
            .WithMany()
            .HasForeignKey(o => o.ApproverId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ApprovalStep>()
            .HasOne(a => a.Approver)
            .WithMany()
            .HasForeignKey(a => a.ApproverId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<WorkflowStep>()
            .HasOne(w => w.Approver)
            .WithMany()
            .HasForeignKey(w => w.ApproverId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SalaryRecord>()
            .HasOne(s => s.Employee)
            .WithMany(e => e.SalaryRecords)
            .HasForeignKey(s => s.EmployeeId);

        modelBuilder.Entity<AbnormalRecord>()
            .HasOne(a => a.Employee)
            .WithMany(e => e.AbnormalRecords)
            .HasForeignKey(a => a.EmployeeId);

        modelBuilder.Entity<AbnormalRecord>()
            .HasOne(a => a.Handler)
            .WithMany()
            .HasForeignKey(a => a.HandlerId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<UserRoleMapping>()
            .HasOne(u => u.Department)
            .WithMany()
            .HasForeignKey(u => u.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ApprovalHistory>()
            .Property(h => h.ActionTime)
            .HasDefaultValueSql("GETUTCDATE()");

        modelBuilder.Entity<ApprovalFlowInstance>()
            .Property(f => f.StartTime)
            .HasDefaultValueSql("GETUTCDATE()");

        modelBuilder.Entity<ApprovalFlowDefinition>()
            .HasIndex(f => new { f.Code, f.Version })
            .IsUnique();

        modelBuilder.Entity<ApprovalTransfer>()
            .Property(t => t.TransferTime)
            .HasDefaultValueSql("GETUTCDATE()");

        modelBuilder.Entity<ApprovalWithdrawal>()
            .Property(w => w.WithdrawTime)
            .HasDefaultValueSql("GETUTCDATE()");

        modelBuilder.Entity<ApprovalStep>()
            .HasIndex(s => new { s.RequestId, s.StepOrder, s.ApprovalRound })
            .IsUnique(false);

        modelBuilder.Entity<ApprovalHistory>()
            .HasIndex(h => new { h.RequestId, h.ApprovalRound })
            .IsUnique(false);
    }
}

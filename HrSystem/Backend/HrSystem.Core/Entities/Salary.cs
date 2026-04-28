using HrSystem.Core.Enums;

namespace HrSystem.Core.Entities;

public class SalaryRecord : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public SalaryStatus Status { get; set; } = SalaryStatus.Pending;
    
    public decimal BasicSalary { get; set; }
    public decimal PerformanceBonus { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal Allowance { get; set; }
    public decimal Deduction { get; set; }
    public decimal Tax { get; set; }
    public decimal Insurance { get; set; }
    public decimal HousingFund { get; set; }
    public decimal NetSalary { get; set; }
    public decimal TotalEarnings => BasicSalary + PerformanceBonus + OvertimePay + Allowance;
    public decimal TotalDeductions => Deduction + Tax + Insurance + HousingFund;
    
    public int AttendanceDays { get; set; }
    public int LateDays { get; set; }
    public int AbsentDays { get; set; }
    public int OvertimeHours { get; set; }
    public int LeaveDays { get; set; }
    
    public string? CalculationDetails { get; set; }
    public DateTime? CalculatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public Guid? CalculatorId { get; set; }
    public Guid? ApproverId { get; set; }
    public string? Remark { get; set; }
}

public class SalaryFormula : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Formula { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
    public string? Condition { get; set; }
    public string FormulaType { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
}

public class SalaryItem : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public bool IsTaxable { get; set; }
    public bool IsInsuranceBase { get; set; }
    public decimal DefaultValue { get; set; }
    public string? Formula { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

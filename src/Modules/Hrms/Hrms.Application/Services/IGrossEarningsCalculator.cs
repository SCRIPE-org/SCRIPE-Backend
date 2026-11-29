using Hrms.Domain.Entities;

namespace Hrms.Application.Services;

public record GrossEarningsCalculationResult(
    PayrollEmployeeResult EmployeeResult,
    IReadOnlyList<PayrollLineItem> LineItems
);

/// <summary>
/// Domain service interface for computing gross earnings from approved HR facts for a specific employee and period.
/// </summary>
public interface IGrossEarningsCalculator
{
    GrossEarningsCalculationResult Calculate(
        StaffMember staff,
        IReadOnlyList<CompensationRecord> compensationRecords,
        IReadOnlyList<CompensationComponent> components,
        IReadOnlyList<AttendanceRecord> attendanceRecords,
        DateOnly periodStart,
        DateOnly periodEnd,
        Guid payrollRunId
    );
}


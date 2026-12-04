using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// Data access interface for payroll periods.
/// </summary>
public interface IPayrollPeriodRepository
{
    Task<PayrollPeriod?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PayrollPeriod?> GetByYearAndMonthAsync(
        int year,
        int month,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<PayrollPeriod>> ListAsync(CancellationToken ct = default);
    Task AddAsync(PayrollPeriod entity, CancellationToken ct = default);
    Task UpdateAsync(PayrollPeriod entity, CancellationToken ct = default);
}

using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// Data access interface for payroll runs and employee calculation results.
/// </summary>
public interface IPayrollRunRepository
{
    Task<PayrollRun?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PayrollRun?> GetLatestDraftByPeriodIdAsync(Guid periodId, CancellationToken ct = default);
    Task<IReadOnlyList<PayrollRun>> ListRunsAsync(
        Guid? periodId = null,
        CancellationToken ct = default
    );
    Task<int> GetRunCountForPeriodAsync(Guid periodId, CancellationToken ct = default);
    Task<PayrollEmployeeResult?> GetEmployeeResultByIdAsync(
        Guid resultId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<PayrollEmployeeResult>> GetEmployeeResultsByRunIdAsync(
        Guid runId,
        CancellationToken ct = default
    );
    Task AddRunAsync(PayrollRun run, CancellationToken ct = default);
    Task UpdateRunAsync(PayrollRun run, CancellationToken ct = default);
    Task RemoveEmployeeResultsAsync(Guid runId, CancellationToken ct = default);
}

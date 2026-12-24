using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

public interface IEmployeeAdvanceRepository
{
    Task<EmployeeAdvance?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeAdvance>> ListAsync(
        Guid? staffMemberId = null,
        EmployeeAdvanceStatus? status = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<EmployeeAdvanceRepayment>> GetDueRepaymentsForPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        int year,
        int month,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<EmployeeAdvanceRepayment>> GetRepaymentsByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    );
    Task AddAsync(EmployeeAdvance advance, CancellationToken ct = default);
    Task AddRepaymentsAsync(
        IEnumerable<EmployeeAdvanceRepayment> repayments,
        CancellationToken ct = default
    );
    Task UpdateAsync(EmployeeAdvance advance, CancellationToken ct = default);
    Task UpdateRepaymentAsync(EmployeeAdvanceRepayment repayment, CancellationToken ct = default);
}

public interface IEmployeePenaltyRepository
{
    Task<EmployeePenalty?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EmployeePenalty>> ListAsync(
        Guid? staffMemberId = null,
        EmployeePenaltyStatus? status = null,
        int? applyYear = null,
        int? applyMonth = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<EmployeePenalty>> GetApprovedForPayrollPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        int year,
        int month,
        CancellationToken ct = default
    );
    Task AddAsync(EmployeePenalty penalty, CancellationToken ct = default);
    Task UpdateAsync(EmployeePenalty penalty, CancellationToken ct = default);
}

public interface IEmployeeCustodyRepository
{
    Task<EmployeeCustody?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeCustody>> ListAsync(
        Guid? staffMemberId = null,
        Guid? projectId = null,
        EmployeeCustodyStatus? status = null,
        bool? outstandingOnly = null,
        CancellationToken ct = default
    );
    Task AddAsync(EmployeeCustody custody, CancellationToken ct = default);
    Task UpdateAsync(EmployeeCustody custody, CancellationToken ct = default);
}

public interface IPayrollBankPaymentRepository
{
    Task<PayrollBankPaymentBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default);
    Task<PayrollBankPaymentBatch?> GetActiveBatchByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    );
    Task<int> GetBatchCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PayrollBankPaymentBatch>> ListBatchesAsync(CancellationToken ct = default);
    Task AddBatchAsync(PayrollBankPaymentBatch batch, CancellationToken ct = default);
    Task UpdateBatchAsync(PayrollBankPaymentBatch batch, CancellationToken ct = default);
}

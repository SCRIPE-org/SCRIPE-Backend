using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IEmploymentContractRepository : IRepository<EmploymentContract, Guid>
{
    Task<IReadOnlyList<EmploymentContract>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<EmploymentContract?> GetActiveContractByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<EmploymentContract>> GetExpiringContractsAsync(
        Guid? tenantId,
        int withinDays,
        CancellationToken ct = default
    );
    Task<bool> ContractNumberExistsAsync(
        Guid? tenantId,
        string contractNumber,
        Guid? excludeContractId = null,
        CancellationToken ct = default
    );
    Task<string> GenerateNextContractNumberAsync(Guid? tenantId, CancellationToken ct = default);
}

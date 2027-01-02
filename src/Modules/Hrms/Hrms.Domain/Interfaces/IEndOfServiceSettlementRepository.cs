using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

public interface IEndOfServiceSettlementRepository
{
    Task<EndOfServiceSettlement?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<EndOfServiceSettlement?> GetActiveByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EndOfServiceSettlement>> ListAsync(
        Guid? staffMemberId = null,
        EndOfServiceStatus? status = null,
        CancellationToken ct = default
    );
    Task AddAsync(EndOfServiceSettlement settlement, CancellationToken ct = default);
    Task UpdateAsync(EndOfServiceSettlement settlement, CancellationToken ct = default);
}

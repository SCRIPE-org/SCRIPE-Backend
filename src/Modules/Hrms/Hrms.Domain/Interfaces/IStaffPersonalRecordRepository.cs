using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IStaffPersonalRecordRepository : IRepository<StaffPersonalRecord, Guid>
{
    Task<StaffPersonalRecord?> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<bool> ExistsForStaffMemberAsync(Guid staffMemberId, CancellationToken ct = default);
    Task<bool> ExistsByNationalIdAsync(
        Guid tenantId,
        string nationalId,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    );
}

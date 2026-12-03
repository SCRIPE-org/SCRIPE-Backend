using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IStaffDocumentRepository : IRepository<StaffDocument, Guid>
{
    Task<IReadOnlyList<StaffDocument>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<StaffDocument>> GetExpiringDocumentsAsync(
        Guid? tenantId,
        int withinDays,
        CancellationToken ct = default
    );
}

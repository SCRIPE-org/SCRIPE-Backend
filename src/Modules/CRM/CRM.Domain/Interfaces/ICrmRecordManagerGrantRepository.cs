using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository for tenant-scoped CRM Manager Grants (<see cref="CrmRecordManagerGrant"/>).
/// </summary>
public interface ICrmRecordManagerGrantRepository
{
    Task<IReadOnlyList<CrmRecordManagerGrant>> GetAllForTenantAsync(
        Guid tenantId,
        bool includeInactive = false,
        CancellationToken ct = default
    );

    Task<CrmRecordManagerGrant?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken ct = default
    );

    Task AddAsync(CrmRecordManagerGrant grant, CancellationToken ct = default);
}

using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for managing tenant encryption key configurations.
/// </summary>
public class TenantEncryptionKeyRepository
    : Repository<CustomFieldTenantEncryptionKey, Guid>,
        ITenantEncryptionKeyRepository
{
    public TenantEncryptionKeyRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<CustomFieldTenantEncryptionKey?> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(k => k.TenantId == tenantId, ct);
    }

    public async Task<CustomFieldTenantEncryptionKey?> GetByTenantCodeAsync(
        string tenantCode,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(k => k.TenantCode.ToLower() == tenantCode.ToLower(), ct);
    }

    public async Task<IReadOnlyList<CustomFieldTenantEncryptionKey>> GetAllKeysAsync(
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters().AsNoTracking().ToListAsync(ct);
    }
}

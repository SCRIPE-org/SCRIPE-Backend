using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// OptionSet repository implementation (P-4).
/// </summary>
public class OptionSetRepository : Repository<OptionSet, Guid>, IOptionSetRepository
{
    public OptionSetRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<bool> StableKeyExistsAsync(
        string stableKey,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // DbSet directly, NOT the base AsNoTracking() helper: that helper appends Where(!IsDeleted),
        // which is precisely the exclusion this check must not have -- see the interface doc. The
        // tenant global filter still applies, which is what scopes this to (TenantId, StableKey).
        return await DbSet
            .AsNoTracking()
            .AnyAsync(
                s => s.StableKey == stableKey && (!excludeId.HasValue || s.Id != excludeId.Value),
                ct
            );
    }

    public async Task<IReadOnlyList<OptionSet>> GetAllVisibleAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .OrderBy(s => s.LabelEn)
            .ThenBy(s => s.StableKey)
            .ToListAsync(ct);
    }
}

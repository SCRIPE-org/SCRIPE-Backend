using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Plan Promotion Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class TenantPlanPromotionRepository
    : Repository<TenantPlanPromotion, Guid>,
        ITenantPlanPromotionRepository
{
    private readonly IRlsElevationScope? _rlsElevation;

    public TenantPlanPromotionRepository(
        EntitlementsDbContext context,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _rlsElevation = rlsElevation;
    }

    public async Task<(IReadOnlyList<TenantPlanPromotion> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(p => p.TenantPlan)
            .Where(p => p.TenantId == tenantId && !p.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // L-10: Use EF.Functions.Like for index-friendly, cross-DB case-insensitive search
            var pattern = $"%{search}%";
            query = query.Where(p =>
                EF.Functions.Like(p.Code, pattern)
                || (p.Description != null && EF.Functions.Like(p.Description, pattern))
            );
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<bool> CodeExistsAsync(
        Guid tenantId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on (TenantId, Code)
        // (TenantPlanPromotionConfiguration) has no filter either, so it applies to
        // soft-deleted rows too — matching here avoids a DbUpdateException on insert when a
        // code collides with a soft-deleted promotion.
        return await AsNoTracking()
            .AnyAsync(
                p =>
                    p.TenantId == tenantId
                    && p.Code == code
                    && (!excludeId.HasValue || p.Id != excludeId.Value),
                ct
            );
    }

    public async Task<TenantPlanPromotion?> GetByCodeAsync(
        Guid tenantId,
        string code,
        CancellationToken ct = default
    )
    {
        var isPreAuthStorefront = _rlsElevation?.CurrentReason == RlsElevationReason.PreAuthLookup;
        var query = isPreAuthStorefront ? AsNoTrackingIgnoreFilters() : AsNoTracking();

        return await query
            .Include(p => p.TenantPlan)
            .FirstOrDefaultAsync(
                p =>
                    p.TenantId == tenantId
                    && p.Code == code
                    && !p.IsDeleted
                    && (!isPreAuthStorefront || p.IsActive),
                ct
            );
    }
}

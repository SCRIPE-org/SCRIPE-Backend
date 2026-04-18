using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

public sealed class TenantPlanPromotionRepository : Repository<TenantPlanPromotion, Guid>, ITenantPlanPromotionRepository
{
    public TenantPlanPromotionRepository(EntitlementsDbContext context) : base(context) { }

    public async Task<(IReadOnlyList<TenantPlanPromotion> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId, int page, int pageSize,
        string? search = null, CancellationToken ct = default)
    {
        var query = AsNoTracking()
            .Include(p => p.TenantPlan)
            .Where(p => p.TenantId == tenantId && !p.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var lower = search.ToLower();
            query = query.Where(p =>
                p.Code.ToLower().Contains(lower) ||
                (p.Description != null && p.Description.ToLower().Contains(lower)));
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
        Guid tenantId, string code, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking().AnyAsync(p =>
            p.TenantId == tenantId &&
            p.Code == code &&
            !p.IsDeleted &&
            (!excludeId.HasValue || p.Id != excludeId.Value), ct);
    }

    public async Task<TenantPlanPromotion?> GetByCodeAsync(
        Guid tenantId, string code, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(p => p.TenantPlan)
            .FirstOrDefaultAsync(p =>
                p.TenantId == tenantId &&
                p.Code == code &&
                !p.IsDeleted, ct);
    }
}

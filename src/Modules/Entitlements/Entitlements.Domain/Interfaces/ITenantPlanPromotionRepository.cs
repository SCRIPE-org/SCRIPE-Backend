using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository interface for Tenant Plan Promotions (Tier 2).
/// </summary>
public interface ITenantPlanPromotionRepository : IRepository<TenantPlanPromotion, Guid>
{
    Task<(IReadOnlyList<TenantPlanPromotion> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId, int page, int pageSize,
        string? search = null, CancellationToken ct = default);

    Task<bool> CodeExistsAsync(
        Guid tenantId, string code, Guid? excludeId = null, CancellationToken ct = default);

    Task<TenantPlanPromotion?> GetByCodeAsync(
        Guid tenantId, string code, CancellationToken ct = default);
}

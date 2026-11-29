using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling tenant plan promotion repository actions.
/// </summary>
public interface ITenantPlanPromotionRepository : IRepository<TenantPlanPromotion, Guid>
{
    Task<(IReadOnlyList<TenantPlanPromotion> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<bool> CodeExistsAsync(
        Guid tenantId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    Task<TenantPlanPromotion?> GetByCodeAsync(
        Guid tenantId,
        string code,
        CancellationToken ct = default
    );
}

using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of ITenantInfoResolver that uses Identity's ITenantRepository
/// to resolve basic tenant information for cross-module consumers.
/// </summary>
public sealed class TenantInfoResolver : ITenantInfoResolver
{
    private readonly ITenantRepository _tenantRepo;

    public TenantInfoResolver(ITenantRepository tenantRepo)
    {
        _tenantRepo = tenantRepo;
    }

    public async Task<TenantBasicInfo?> GetByIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await _tenantRepo.GetByIdAsync(tenantId, ct);
        if (tenant == null) return null;

        return new TenantBasicInfo(tenant.Id, tenant.Name, tenant.Code ?? "");
    }

    public async Task<Dictionary<Guid, TenantBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> tenantIds, CancellationToken ct = default)
    {
        var ids = tenantIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, TenantBasicInfo>();

        var tenants = await _tenantRepo.FindAsync(t => ids.Contains(t.Id), ct);

        return tenants.ToDictionary(
            t => t.Id,
            t => new TenantBasicInfo(t.Id, t.Name, t.Code ?? "")
        );
    }
}

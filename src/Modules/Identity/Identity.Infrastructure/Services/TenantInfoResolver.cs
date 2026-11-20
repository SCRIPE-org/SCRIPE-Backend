using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of ITenantInfoResolver that uses Identity's ITenantRepository
/// to resolve basic tenant information for cross-module consumers.
/// </summary>
public sealed class TenantInfoResolver : ITenantInfoResolver
{
    private readonly ITenantRepository _tenantRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantInfoResolver"/>.
    /// </summary>
    public TenantInfoResolver(ITenantRepository tenantRepo)
    {
        _tenantRepo = tenantRepo;
    }

    /// <inheritdoc />
    public async Task<TenantBasicInfo?> GetByIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Load with settings to populate branding fields for emails/PDFs
        var tenant = await _tenantRepo.GetByIdWithSettingsAsync(tenantId, ct);
        return tenant == null ? null : MapToBasicInfo(tenant);
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, TenantBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        var ids = tenantIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, TenantBasicInfo>();

        var tenants = await _tenantRepo.FindAsync(t => ids.Contains(t.Id), ct);

        return tenants.ToDictionary(t => t.Id, MapToBasicInfo);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantBasicInfo>> SearchAsync(
        string? search,
        int maxResults = 50,
        CancellationToken ct = default
    )
    {
        // GetPagedAsync returns all non-deleted tenants.
        // There is no seeded "System" tenant entity to exclude — the system super admin
        // has TenantId = null (not its own tenant row). All tenants in the DB are legitimate
        // user-created tenants eligible for Connect onboarding.
        var (items, _) = await _tenantRepo.GetPagedAsync(
            page: 1,
            pageSize: maxResults,
            parentTenantId: null,
            search: search,
            accessibleTenantIds: null,
            ct: ct
        );

        return items.Select(MapToBasicInfo).ToList();
    }

    /// <inheritdoc />
    public async Task<TenantBasicInfo?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        var tenant = await _tenantRepo.GetByCodeAsync(code, ct);
        return tenant == null ? null : MapToBasicInfo(tenant);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<TenantBasicInfo> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 500);

        var (items, totalCount) = await _tenantRepo.GetPagedAsync(
            page: normalizedPage,
            pageSize: normalizedPageSize,
            parentTenantId: null,
            search: null,
            accessibleTenantIds: null,
            ct: ct
        );

        var mapped = items.Select(MapToBasicInfo).ToList();
        return (mapped, totalCount);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default)
    {
        var ids = await _tenantRepo.GetInternalTenantIdsAsync(ct);
        return ids.ToHashSet();
    }

    private static TenantBasicInfo MapToBasicInfo(Tenant tenant) =>
        new(
            tenant.Id,
            tenant.Name,
            tenant.Code ?? "",
            LogoUrl: tenant.Settings?.LogoUrl,
            PrimaryColor: tenant.Settings?.PrimaryColor,
            SecondaryColor: tenant.Settings?.SecondaryColor,
            CompanyName: tenant.Settings?.CompanyName,
            IsInternal: tenant.IsInternal,
            CountryCode: tenant.CountryCode
        );
}

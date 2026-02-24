using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Enforces tenant quota limits with dual-source resolution:
///   1. IFeatureChecker (Edition-based limits from Entitlements module)
///   2. TenantSettings (legacy per-tenant configuration)
///
/// Resolution: FeatureChecker limit → TenantSettings limit → Unlimited (-1)
///
/// When the Entitlements module is not deployed, IFeatureChecker is NoOp
/// (returns -1 for all limits), so TenantSettings is the effective source.
/// </summary>
public class TenantQuotaService : ITenantQuotaService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;

    public TenantQuotaService(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IFeatureChecker featureChecker,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _featureChecker = featureChecker;
        _l = localizer;
    }

    public async Task<Result> CanCreateAdminAsync(Guid tenantId, CancellationToken ct = default)
    {
        var maxAdmins = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.MaxAdminsPerTenant",
            s => s?.MaxAdmins ?? -1,
            ct
        );

        if (maxAdmins == -1)
            return Result.Success();

        var currentCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxAdmins)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("admin"),
                        current = currentCount,
                        max = maxAdmins,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateRoleAsync(Guid tenantId, CancellationToken ct = default)
    {
        var maxRoles = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.MaxRolesPerTenant",
            s => s?.MaxRoles ?? -1,
            ct
        );

        if (maxRoles == -1)
            return Result.Success();

        var currentCount = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxRoles)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("role"),
                        current = currentCount,
                        max = maxRoles,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateSubTenantAsync(
        Guid parentTenantId,
        CancellationToken ct = default
    )
    {
        var maxSubTenants = await GetEffectiveLimitAsync(
            parentTenantId,
            "Identity.MaxDirectChildren",
            s => s?.MaxSubTenants ?? -1,
            ct
        );

        if (maxSubTenants == -1)
            return Result.Success();

        var currentCount = await _tenantRepository.CountChildrenAsync(parentTenantId, ct);
        if (currentCount >= maxSubTenants)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("subTenant"),
                        current = currentCount,
                        max = maxSubTenants,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<TenantQuotaStatus> GetQuotaStatusAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var maxAdmins = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.MaxAdminsPerTenant",
            s => s?.MaxAdmins ?? -1,
            ct
        );
        var maxRoles = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.MaxRolesPerTenant",
            s => s?.MaxRoles ?? -1,
            ct
        );
        var maxSubTenants = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.MaxDirectChildren",
            s => s?.MaxSubTenants ?? -1,
            ct
        );

        var currentAdmins = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        var currentRoles = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        var currentSubTenants = await _tenantRepository.CountChildrenAsync(tenantId, ct);

        return new TenantQuotaStatus(
            CurrentAdmins: currentAdmins,
            MaxAdmins: maxAdmins,
            CurrentRoles: currentRoles,
            MaxRoles: maxRoles,
            CurrentSubTenants: currentSubTenants,
            MaxSubTenants: maxSubTenants
        );
    }

    /// <summary>
    /// Resolve the effective quota limit using dual-source:
    ///   1. IFeatureChecker (Edition-based) — if not -1 (unlimited), this wins
    ///   2. TenantSettings (legacy) — fallback
    ///   3. -1 (unlimited) — if neither source has a limit
    /// </summary>
    private async Task<int> GetEffectiveLimitAsync(
        Guid tenantId,
        string featureName,
        Func<TenantSettings?, int> settingsSelector,
        CancellationToken ct
    )
    {
        // 1. Check FeatureChecker first (Edition-based)
        var featureLimit = await _featureChecker.GetLimitAsync(tenantId, featureName, ct);
        if (featureLimit != -1)
            return featureLimit;

        // 2. Fall back to TenantSettings
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        var settingsLimit = settingsSelector(settings);
        return settingsLimit;
    }

    /// <summary>
    /// Gets effective settings for a tenant, with inheritance from parent if not set.
    /// </summary>
    private async Task<TenantSettings?> GetEffectiveSettingsAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var tenant = await _tenantRepository.GetByIdAsync(
            tenantId,
            ["Settings", "ParentTenant.Settings"],
            ct
        );
        if (tenant == null)
            return null;

        if (tenant.Settings != null)
            return tenant.Settings;

        if (tenant.ParentTenantId.HasValue)
            return await GetEffectiveSettingsAsync(tenant.ParentTenantId.Value, ct);

        return null;
    }
}

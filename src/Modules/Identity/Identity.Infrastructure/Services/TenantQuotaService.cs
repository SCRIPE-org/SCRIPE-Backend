using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Enforces tenant quota limits with inheritance from parent tenant.
/// </summary>
public class TenantQuotaService : ITenantQuotaService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ILocalizer _l;

    public TenantQuotaService(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _l = localizer;
    }

    public async Task<Result> CanCreateAdminAsync(Guid tenantId, CancellationToken ct = default)
    {
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        var maxAdmins = settings?.MaxAdmins ?? -1;

        if (maxAdmins == -1)
        {
            return Result.Success(); // Unlimited
        }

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
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        var maxRoles = settings?.MaxRoles ?? -1;

        if (maxRoles == -1)
        {
            return Result.Success(); // Unlimited
        }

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
        var settings = await GetEffectiveSettingsAsync(parentTenantId, ct);
        var maxSubTenants = settings?.MaxSubTenants ?? -1;

        if (maxSubTenants == -1)
        {
            return Result.Success(); // Unlimited
        }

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
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);

        var currentAdmins = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        var currentRoles = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        var currentSubTenants = await _tenantRepository.CountChildrenAsync(tenantId, ct);

        return new TenantQuotaStatus(
            CurrentAdmins: currentAdmins,
            MaxAdmins: settings?.MaxAdmins ?? -1,
            CurrentRoles: currentRoles,
            MaxRoles: settings?.MaxRoles ?? -1,
            CurrentSubTenants: currentSubTenants,
            MaxSubTenants: settings?.MaxSubTenants ?? -1
        );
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
        {
            return null;
        }

        // If this tenant has settings, use them
        if (tenant.Settings != null)
        {
            return tenant.Settings;
        }

        // Otherwise, inherit from parent
        if (tenant.ParentTenantId.HasValue)
        {
            return await GetEffectiveSettingsAsync(tenant.ParentTenantId.Value, ct);
        }

        return null;
    }
}

using Core.Application.Common;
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

    public TenantQuotaService(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository)
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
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
            return Error.Validation($"Admin quota limit reached ({currentCount}/{maxAdmins}). Contact your administrator to increase the limit.");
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
            return Error.Validation($"Role quota limit reached ({currentCount}/{maxRoles}). Contact your administrator to increase the limit.");
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateSubTenantAsync(Guid parentTenantId, CancellationToken ct = default)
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
            return Error.Validation($"Sub-tenant quota limit reached ({currentCount}/{maxSubTenants}). Contact your administrator to increase the limit.");
        }

        return Result.Success();
    }

    public async Task<TenantQuotaStatus> GetQuotaStatusAsync(Guid tenantId, CancellationToken ct = default)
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
    private async Task<TenantSettings?> GetEffectiveSettingsAsync(Guid tenantId, CancellationToken ct)
    {
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings", "ParentTenant.Settings"], ct);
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

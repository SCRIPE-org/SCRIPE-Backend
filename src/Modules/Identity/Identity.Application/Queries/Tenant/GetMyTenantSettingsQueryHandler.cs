using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetMyTenantSettingsQuery - get settings for current user's tenant
/// Requires: tenant_settings.view permission
/// </summary>
public sealed class GetMyTenantSettingsQueryHandler
    : IQueryHandler<GetMyTenantSettingsQuery, TenantSettingsResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<TenantSettingsResponse>> Handle(
        GetMyTenantSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Validation("System administrators do not have tenant settings. Please select a specific tenant.");
        }

        // Fetch tenant with settings and parent settings (for inheritance)
        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings", "ParentTenant.Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Get effective settings (with inheritance)
        var settings = GetEffectiveSettings(tenant);
        
        return new TenantSettingsResponse
        {
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = settings?.PasswordMinLength ?? 8,
            PasswordRequireUppercase = settings?.PasswordRequireUppercase ?? true,
            PasswordRequireNumber = settings?.PasswordRequireNumber ?? true,
            PasswordRequireSpecial = settings?.PasswordRequireSpecial ?? false,
            PasswordExpiryDays = settings?.PasswordExpiryDays,
            LoginLockoutThreshold = settings?.LoginLockoutThreshold ?? 5,
            LoginLockoutMinutes = settings?.LoginLockoutMinutes ?? 15,
            Require2FA = settings?.Require2FA ?? false,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = settings?.PrimaryColor,
            CompanyName = settings?.CompanyName
        };
    }

    private static Identity.Domain.Entities.TenantSettings? GetEffectiveSettings(Identity.Domain.Entities.Tenant tenant)
    {
        // If tenant has own settings, use them
        if (tenant.Settings != null)
            return tenant.Settings;
            
        // Otherwise inherit from parent
        if (tenant.ParentTenant?.Settings != null)
            return tenant.ParentTenant.Settings;
            
        return null;
    }
}

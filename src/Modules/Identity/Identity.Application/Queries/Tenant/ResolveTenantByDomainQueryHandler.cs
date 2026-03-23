using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Resolves a tenant by domain or code for pre-authentication branding.
/// Supports two resolution modes:
///   1. ?domain=acme.nexora.com  — production hostname lookup via TenantDomain entity
///   2. ?code=ACME               — dev/testing code-based lookup (localhost fallback)
/// Anonymous — no authentication required.
/// </summary>
public sealed class ResolveTenantByDomainQueryHandler
    : IQueryHandler<ResolveTenantByDomainQuery, PublicTenantBrandingDto>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ITenantDomainRepository _domainRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public ResolveTenantByDomainQueryHandler(
        ITenantRepository tenantRepository,
        ITenantDomainRepository domainRepository,
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _domainRepository = domainRepository;
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<PublicTenantBrandingDto>> Handle(
        ResolveTenantByDomainQuery request,
        CancellationToken ct)
    {
        Identity.Domain.Entities.Tenant? tenant = null;

        // Mode 1: Resolve by domain (production)
        if (!string.IsNullOrWhiteSpace(request.DomainName))
        {
            var domainRecord = await _domainRepository.GetByDomainAsync(request.DomainName, ct);
            if (domainRecord != null && domainRecord.IsVerified)
            {
                tenant = domainRecord.Tenant;
            }
        }
        // Mode 2: Resolve by code (dev fallback)
        else if (!string.IsNullOrWhiteSpace(request.Code))
        {
            tenant = await _tenantRepository.GetByCodeAsync(request.Code, ct);
            if (tenant != null)
            {
                // GetByCodeAsync doesn't eager-load Settings, so fetch with settings
                tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenant.Id, ct);
            }
        }
        // No domain or code → return system defaults (base domain / localhost)
        // This allows the login page to display system-admin-published branding

        if (tenant == null)
        {
            // No tenant resolved — return system-level defaults
            return await ReturnSystemDefaults(ct);
        }

        // Deleted tenants are truly gone — return 404
        if (tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Determine tenant status for suspended/canceled tenants
        string? status = null;
        string? statusReason = null;
        if (tenant.IsSuspended)
        {
            status = tenant.SuspensionType?.Equals("Canceled", StringComparison.OrdinalIgnoreCase) == true
                ? "canceled"
                : "suspended";
            statusReason = tenant.SuspensionReason;
        }

        var settings = tenant.Settings;

        // Fetch system defaults for inheritance — tenants without custom branding
        // inherit platform-wide defaults set by the system admin.
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);

        return new PublicTenantBrandingDto(
            TenantId: _idEncryption.Encrypt(tenant.Id),
            Name: tenant.Name,
            CompanyName: settings?.CompanyName ?? sys?.DefaultCompanyName,
            LogoUrl: settings?.LogoUrl ?? sys?.DefaultLogoUrl,
            FaviconUrl: settings?.FaviconUrl ?? sys?.DefaultFaviconUrl,
            PrimaryColor: settings?.PrimaryColor ?? sys?.DefaultPrimaryColor,
            SecondaryColor: settings?.SecondaryColor ?? sys?.DefaultSecondaryColor,
            LoginHeadline: settings?.LoginHeadline ?? sys?.DefaultLoginHeadline,
            LoginSubtitle: settings?.LoginSubtitle ?? sys?.DefaultLoginSubtitle,
            IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
            LoginBrandingJson: settings?.IsSafeMode == true ? null
                : (settings?.LoginBrandingJson ?? sys?.LoginBrandingJson),
            LoginTextOverridesJson: settings?.IsSafeMode == true ? null : settings?.LoginTextOverridesJson,
            CustomFeaturesJson: settings?.IsSafeMode == true ? null : settings?.CustomFeaturesJson,
            SlotConfigJson: settings?.IsSafeMode == true ? null
                : (settings?.SlotConfigJson ?? sys?.SlotConfigJson),
            DashboardThemeJson: settings?.DashboardThemeJson ?? sys?.DashboardThemeJson,
            TermsOfServiceUrl: settings?.TermsOfServiceUrl ?? sys?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl: settings?.PrivacyPolicyUrl ?? sys?.DefaultPrivacyPolicyUrl,
            IsSafeMode: settings?.IsSafeMode ?? false,
            Status: status,
            StatusReason: statusReason
        );
    }

    /// <summary>
    /// Returns system-level branding defaults when no tenant is resolved.
    /// Used on base domain / localhost where no tenant context exists.
    /// </summary>
    private async Task<Result<PublicTenantBrandingDto>> ReturnSystemDefaults(CancellationToken ct)
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);

        return new PublicTenantBrandingDto(
            TenantId: null!,
            Name: sys?.DefaultCompanyName ?? "NEXORA",
            CompanyName: sys?.DefaultCompanyName,
            LogoUrl: sys?.DefaultLogoUrl,
            FaviconUrl: sys?.DefaultFaviconUrl,
            PrimaryColor: sys?.DefaultPrimaryColor,
            SecondaryColor: sys?.DefaultSecondaryColor,
            LoginHeadline: sys?.DefaultLoginHeadline,
            LoginSubtitle: sys?.DefaultLoginSubtitle,
            IdentityProviderMode: "inherit",
            LoginBrandingJson: sys?.LoginBrandingJson,
            LoginTextOverridesJson: null,
            CustomFeaturesJson: null,
            SlotConfigJson: sys?.SlotConfigJson,
            DashboardThemeJson: sys?.DashboardThemeJson,
            TermsOfServiceUrl: sys?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl: sys?.DefaultPrivacyPolicyUrl,
            IsSafeMode: false,
            Status: null,
            StatusReason: null
        );
    }
}

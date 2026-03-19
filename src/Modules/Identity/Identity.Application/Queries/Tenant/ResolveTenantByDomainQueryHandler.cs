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
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public ResolveTenantByDomainQueryHandler(
        ITenantRepository tenantRepository,
        ITenantDomainRepository domainRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _domainRepository = domainRepository;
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
        else
        {
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.required", new { field = "domain or code" }]);
        }

        if (tenant == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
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

        return new PublicTenantBrandingDto(
            TenantId: _idEncryption.Encrypt(tenant.Id),
            Name: tenant.Name,
            CompanyName: settings?.CompanyName,
            LogoUrl: settings?.LogoUrl,
            FaviconUrl: settings?.FaviconUrl,
            PrimaryColor: settings?.PrimaryColor,
            SecondaryColor: settings?.SecondaryColor,
            LoginHeadline: settings?.LoginHeadline,
            LoginSubtitle: settings?.LoginSubtitle,
            IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
            LoginBrandingJson: settings?.IsSafeMode == true ? null : settings?.LoginBrandingJson,
            LoginTextOverridesJson: settings?.IsSafeMode == true ? null : settings?.LoginTextOverridesJson,
            CustomFeaturesJson: settings?.IsSafeMode == true ? null : settings?.CustomFeaturesJson,
            SlotConfigJson: settings?.IsSafeMode == true ? null : settings?.SlotConfigJson,
            DashboardThemeJson: settings?.DashboardThemeJson,
            TermsOfServiceUrl: settings?.TermsOfServiceUrl,
            PrivacyPolicyUrl: settings?.PrivacyPolicyUrl,
            IsSafeMode: settings?.IsSafeMode ?? false,
            Status: status,
            StatusReason: statusReason
        );
    }
}

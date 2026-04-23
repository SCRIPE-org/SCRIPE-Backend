using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using System.Text.Json;
using Microsoft.Extensions.Logging;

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
    private readonly ILogger<ResolveTenantByDomainQueryHandler> _logger;

    public ResolveTenantByDomainQueryHandler(
        ITenantRepository tenantRepository,
        ITenantDomainRepository domainRepository,
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ILogger<ResolveTenantByDomainQueryHandler> logger)
    {
        _tenantRepository = tenantRepository;
        _domainRepository = domainRepository;
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _l = localizer;
        _logger = logger;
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

        // Resolve auth page branding with deep-merge logic
        string? resolvedLoginBrandingJson = settings?.IsSafeMode == true ? null
            : (settings?.LoginBrandingJson ?? sys?.LoginBrandingJson);
        string? authPagesBrandingJson = settings?.IsSafeMode == true ? null : settings?.AuthPagesBrandingJson;

        // If a specific page is requested AND auth pages branding exists,
        // deep-merge page overrides into login branding (server-side resolution)
        if (!string.IsNullOrWhiteSpace(request.Page) && request.Page != "login"
            && !string.IsNullOrWhiteSpace(authPagesBrandingJson)
            && !string.IsNullOrWhiteSpace(resolvedLoginBrandingJson))
        {
            resolvedLoginBrandingJson = MergePageBranding(
                resolvedLoginBrandingJson, authPagesBrandingJson, request.Page);
        }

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
            LoginBrandingJson: resolvedLoginBrandingJson,
            LoginTextOverridesJson: settings?.IsSafeMode == true ? null : settings?.LoginTextOverridesJson,
            CustomFeaturesJson: settings?.IsSafeMode == true ? null : settings?.CustomFeaturesJson,
            SlotConfigJson: settings?.IsSafeMode == true ? null
                : (settings?.SlotConfigJson ?? sys?.SlotConfigJson),
            DashboardThemeJson: settings?.DashboardThemeJson ?? sys?.DashboardThemeJson,
            AuthPagesBrandingJson: authPagesBrandingJson,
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
            AuthPagesBrandingJson: null,
            TermsOfServiceUrl: sys?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl: sys?.DefaultPrivacyPolicyUrl,
            IsSafeMode: false,
            Status: null,
            StatusReason: null
        );
    }

    /// <summary>
    /// Deep-merge page-specific overrides into the base login branding.
    /// Server-side resolution: login tokens + page overrides → merged branding for that page.
    /// </summary>
    private string MergePageBranding(string loginBrandingJson, string authPagesJson, string page)
    {
        try
        {
            using var authPagesDoc = JsonDocument.Parse(authPagesJson);
            var root = authPagesDoc.RootElement;

            // Navigate to pages.{page}
            if (!root.TryGetProperty("pages", out var pagesEl)
                || !pagesEl.TryGetProperty(page, out var pageEl))
                return loginBrandingJson;

            // If page inherits login, return login branding as-is
            if (pageEl.TryGetProperty("inherit", out var inheritEl) && inheritEl.GetBoolean())
            {
                // Even with inherit=true, merge any overrides if present
                if (!pageEl.TryGetProperty("overrides", out var overridesEl)
                    || overridesEl.ValueKind == JsonValueKind.Null
                    || overridesEl.EnumerateObject().Count() == 0)
                    return loginBrandingJson;

                return DeepMerge(loginBrandingJson, overridesEl.GetRawText(), page);
            }

            // inherit=false: use overrides as standalone if present, else return login
            if (pageEl.TryGetProperty("overrides", out var standaloneEl)
                && standaloneEl.ValueKind != JsonValueKind.Null)
            {
                return DeepMerge(loginBrandingJson, standaloneEl.GetRawText(), page);
            }

            return loginBrandingJson;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to merge auth page branding for page {Page}. Falling back to login branding.",
                page
            );
            return loginBrandingJson;
        }
    }

    /// <summary>
    /// Merge source JSON properties over target JSON. Source keys override target.
    /// </summary>
    private string DeepMerge(string targetJson, string sourceJson, string page)
    {
        try
        {
            using var targetDoc = JsonDocument.Parse(targetJson);
            using var sourceDoc = JsonDocument.Parse(sourceJson);

            var merged = new Dictionary<string, JsonElement>();

            foreach (var prop in targetDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            foreach (var prop in sourceDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            return JsonSerializer.Serialize(merged);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to deep-merge auth page branding for page {Page}. Keeping target JSON.",
                page
            );
            return targetJson;
        }
    }
}

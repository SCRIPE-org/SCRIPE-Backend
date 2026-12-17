using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Hosting;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Resolves a tenant by domain or code for pre-authentication branding.
/// Supports two resolution modes:
///   1. ?domain=acme.scripe.org  — production hostname lookup via TenantDomain entity
///   2. ?code=ACME               — dev/testing code-based lookup (localhost fallback)
/// Anonymous — no authentication required.
/// </summary>
public sealed partial class ResolveTenantByDomainQueryHandler
    : IRequestHandler<ResolveTenantByDomainQuery, Result<PublicTenantBrandingDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ITenantDomainRepository _domainRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IHostEnvironment? _hostEnvironment;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="ResolveTenantByDomainQueryHandler"/>.
    /// </summary>
    public ResolveTenantByDomainQueryHandler(
        ITenantRepository tenantRepository,
        ITenantDomainRepository domainRepository,
        ICustomizationRepository customizationRepo,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IHostEnvironment? hostEnvironment = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _domainRepository = domainRepository;
        _customizationRepo = customizationRepo;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _l = localizer;
        _hostEnvironment = hostEnvironment;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles <see cref="ResolveTenantByDomainQuery"/> by resolving public tenant branding or falling back to system defaults.
    /// </summary>
    /// <param name="request">The tenant domain/code resolution query.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the resolved public branding DTO.</returns>
    public async Task<Result<PublicTenantBrandingDto>> Handle(
        ResolveTenantByDomainQuery request,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.Tenant? tenant = null;
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            "ResolveTenantByDomainQueryHandler.ResolvePublicBranding"
        );

        var hasExplicitLookup =
            !string.IsNullOrWhiteSpace(request.DomainName)
            || !string.IsNullOrWhiteSpace(request.Code);

        // Mode 1: Resolve by domain (production + Development-only *.localhost subdomain)
        if (!string.IsNullOrWhiteSpace(request.DomainName))
        {
            var normalizedHost = request.DomainName.Trim();
            var colonIdx = normalizedHost.IndexOf(':');
            if (colonIdx > 0)
                normalizedHost = normalizedHost[..colonIdx];
            normalizedHost = normalizedHost.TrimEnd('.').ToLowerInvariant();

            var domainRecord = await _domainRepository.GetByDomainAsync(normalizedHost, ct);
            if (
                domainRecord != null
                && domainRecord.IsVerified
                && domainRecord.IsActive
                && !domainRecord.IsDeleted
            )
            {
                tenant = domainRecord.Tenant;
            }
            else if (
                _hostEnvironment?.IsDevelopment() == true
                && normalizedHost.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            )
            {
                var sub = normalizedHost[..^".localhost".Length];
                if (!string.IsNullOrWhiteSpace(sub) && !sub.Contains('.'))
                {
                    var bySub = await _tenantRepository.GetByCodeAsync(sub, ct);
                    if (bySub != null)
                        tenant = await _tenantRepository.GetByIdWithSettingsAsync(bySub.Id, ct);
                }
            }
        }
        // Mode 2: Resolve by code (dev / _tenant query parameter)
        else if (!string.IsNullOrWhiteSpace(request.Code))
        {
            tenant = await _tenantRepository.GetByCodeAsync(request.Code, ct);
            if (tenant != null)
            {
                // GetByCodeAsync doesn't eager-load Settings, so fetch with settings
                tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenant.Id, ct);
            }
        }

        // BAM-04: an explicit tenant lookup that misses or resolves to a deleted/inactive tenant
        // MUST fail closed — never silently fall back to the platform branding/provider list.
        if (hasExplicitLookup)
        {
            if (tenant == null || tenant.IsDeleted || !tenant.IsActive)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }
        else if (tenant == null)
        {
            return await ReturnSystemDefaults(ct);
        }

        // Determine tenant status for suspended/canceled tenants without leaking internal StatusReason
        string? status = null;
        string? statusReason = null;
        if (tenant.IsSuspended)
        {
            status =
                tenant.SuspensionType?.Equals("Canceled", StringComparison.OrdinalIgnoreCase)
                == true
                    ? "canceled"
                    : "suspended";
        }

        var settings = tenant.Settings;

        // Fetch system defaults for inheritance — tenants without custom branding
        // inherit platform-wide defaults set by the system admin.
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
        var isSafeMode = settings?.IsSafeMode == true;

        // Resolve auth page branding with deep-merge logic
        string? resolvedLoginBrandingJson = isSafeMode
            ? null
            : (settings?.LoginBrandingJson ?? sys?.LoginBrandingJson);
        string? authPagesBrandingJson = isSafeMode ? null : settings?.AuthPagesBrandingJson;

        // If a specific page is requested AND auth pages branding exists,
        // deep-merge page overrides into login branding (server-side resolution)
        if (
            !string.IsNullOrWhiteSpace(request.Page)
            && request.Page != "login"
            && !string.IsNullOrWhiteSpace(authPagesBrandingJson)
            && !string.IsNullOrWhiteSpace(resolvedLoginBrandingJson)
        )
        {
            resolvedLoginBrandingJson = MergePageBranding(
                resolvedLoginBrandingJson,
                authPagesBrandingJson,
                request.Page
            );
        }

        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(tenant.Id, ct);

        return new PublicTenantBrandingDto(
            TenantId: _idEncryption.Encrypt(tenant.Id),
            Name: tenant.Name,
            CompanyName: isSafeMode
                ? sys?.DefaultCompanyName
                : (settings?.CompanyName ?? sys?.DefaultCompanyName),
            LogoUrl: isSafeMode ? sys?.DefaultLogoUrl : (settings?.LogoUrl ?? sys?.DefaultLogoUrl),
            FaviconUrl: isSafeMode
                ? sys?.DefaultFaviconUrl
                : (settings?.FaviconUrl ?? sys?.DefaultFaviconUrl),
            PrimaryColor: isSafeMode
                ? sys?.DefaultPrimaryColor
                : (settings?.PrimaryColor ?? sys?.DefaultPrimaryColor),
            SecondaryColor: isSafeMode
                ? sys?.DefaultSecondaryColor
                : (settings?.SecondaryColor ?? sys?.DefaultSecondaryColor),
            LoginHeadline: isSafeMode
                ? sys?.DefaultLoginHeadline
                : (settings?.LoginHeadline ?? sys?.DefaultLoginHeadline),
            LoginSubtitle: isSafeMode
                ? sys?.DefaultLoginSubtitle
                : (settings?.LoginSubtitle ?? sys?.DefaultLoginSubtitle),
            IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
            LoginBrandingJson: resolvedLoginBrandingJson,
            LoginTextOverridesJson: isSafeMode ? null : settings?.LoginTextOverridesJson,
            CustomFeaturesJson: isSafeMode ? null : settings?.CustomFeaturesJson,
            SlotConfigJson: isSafeMode ? null : (settings?.SlotConfigJson ?? sys?.SlotConfigJson),
            DashboardThemeJson: isSafeMode
                ? null
                : (settings?.DashboardThemeJson ?? sys?.DashboardThemeJson),
            AuthPagesBrandingJson: authPagesBrandingJson,
            TermsOfServiceUrl: isSafeMode
                ? sys?.DefaultTermsOfServiceUrl
                : (settings?.TermsOfServiceUrl ?? sys?.DefaultTermsOfServiceUrl),
            PrivacyPolicyUrl: isSafeMode
                ? sys?.DefaultPrivacyPolicyUrl
                : (settings?.PrivacyPolicyUrl ?? sys?.DefaultPrivacyPolicyUrl),
            IsSafeMode: isSafeMode,
            DraftBrandingJson: null,
            Status: status,
            StatusReason: statusReason,
            PasswordPolicy: passwordPolicy,
            AuthenticationMode: settings?.AuthenticationMode
                ?? Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
            AllowOwnerBreakGlassLocalLogin: settings?.AllowOwnerBreakGlassLocalLogin ?? true
        );
    }
}

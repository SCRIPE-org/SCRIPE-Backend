using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetCurrentTenantBrandingQuery
/// </summary>
public sealed class GetCurrentTenantBrandingQueryHandler
    : IRequestHandler<GetCurrentTenantBrandingQuery, Result<PublicTenantBrandingDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantBrandingQueryHandler"/>.
    /// </summary>
    public GetCurrentTenantBrandingQueryHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepository,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepository = customizationRepository;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantBrandingQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PublicTenantBrandingDto>> Handle(
        GetCurrentTenantBrandingQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            // System admin — return system branding defaults
            var sysSettings = await _customizationRepository.GetSystemSettingsAsync(ct);
            var systemPolicy = await _securityPolicyService.GetPasswordPolicyAsync(null, ct);
            return Result<PublicTenantBrandingDto>.Success(
                new PublicTenantBrandingDto(
                    TenantId: null,
                    Name: _configuration["Branding:PlatformName"] ?? "SCRIPE",
                    CompanyName: sysSettings?.DefaultCompanyName,
                    LogoUrl: sysSettings?.DefaultLogoUrl,
                    FaviconUrl: sysSettings?.DefaultFaviconUrl,
                    PrimaryColor: sysSettings?.DefaultPrimaryColor,
                    SecondaryColor: sysSettings?.DefaultSecondaryColor,
                    LoginHeadline: sysSettings?.DefaultLoginHeadline,
                    LoginSubtitle: sysSettings?.DefaultLoginSubtitle,
                    IdentityProviderMode: "inherit",
                    LoginBrandingJson: sysSettings?.LoginBrandingJson,
                    SlotConfigJson: sysSettings?.SlotConfigJson,
                    DashboardThemeJson: sysSettings?.DashboardThemeJson,
                    AllowAdminThemeOverride: true,
                    AllowedAdminSettingsJson: null,
                    AuthPagesBrandingJson: null,
                    TermsOfServiceUrl: sysSettings?.DefaultTermsOfServiceUrl,
                    PrivacyPolicyUrl: sysSettings?.DefaultPrivacyPolicyUrl,
                    DraftBrandingJson: null,
                    SettingsVersion: sysSettings?.SettingsVersion ?? 0,
                    Mode: "system",
                    PasswordPolicy: systemPolicy
                )
            );
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct);
        if (tenant == null)
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");

        var settings = tenant.Settings
            ?? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId.Value, ct);
        var systemDefaults = await _customizationRepository.GetSystemSettingsAsync(ct);
        var isSafeMode = settings?.IsSafeMode == true;
        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(
            tenantId.Value,
            ct
        );
        return Result<PublicTenantBrandingDto>.Success(
            new PublicTenantBrandingDto(
                TenantId: _idEncryption.Encrypt(tenant.Id),
                Name: tenant.Name,
                CompanyName: isSafeMode
                    ? systemDefaults?.DefaultCompanyName
                    : (settings?.CompanyName ?? systemDefaults?.DefaultCompanyName),
                LogoUrl: isSafeMode
                    ? systemDefaults?.DefaultLogoUrl
                    : (settings?.LogoUrl ?? systemDefaults?.DefaultLogoUrl),
                FaviconUrl: isSafeMode
                    ? systemDefaults?.DefaultFaviconUrl
                    : (settings?.FaviconUrl ?? systemDefaults?.DefaultFaviconUrl),
                PrimaryColor: isSafeMode
                    ? Validation.TenantSettingsColorRules.NormalizeReadableHexColor(
                        systemDefaults?.DefaultPrimaryColor
                    )
                    : Validation.TenantSettingsColorRules.NormalizeReadableHexColor(
                        settings?.PrimaryColor ?? systemDefaults?.DefaultPrimaryColor
                    ),
                SecondaryColor: isSafeMode
                    ? Validation.TenantSettingsColorRules.NormalizeReadableHexColor(
                        systemDefaults?.DefaultSecondaryColor
                    )
                    : Validation.TenantSettingsColorRules.NormalizeReadableHexColor(
                        settings?.SecondaryColor ?? systemDefaults?.DefaultSecondaryColor
                    ),
                LoginHeadline: isSafeMode
                    ? systemDefaults?.DefaultLoginHeadline
                    : (settings?.LoginHeadline ?? systemDefaults?.DefaultLoginHeadline),
                LoginSubtitle: isSafeMode
                    ? systemDefaults?.DefaultLoginSubtitle
                    : (settings?.LoginSubtitle ?? systemDefaults?.DefaultLoginSubtitle),
                IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
                LoginBrandingJson: isSafeMode
                    ? null
                    : (settings?.LoginBrandingJson ?? systemDefaults?.LoginBrandingJson),
                LoginTextOverridesJson: isSafeMode ? null : settings?.LoginTextOverridesJson,
                CustomFeaturesJson: isSafeMode ? null : settings?.CustomFeaturesJson,
                SlotConfigJson: isSafeMode
                    ? null
                    : (settings?.SlotConfigJson ?? systemDefaults?.SlotConfigJson),
                DashboardThemeJson: isSafeMode
                    ? null
                    : (settings?.DashboardThemeJson ?? systemDefaults?.DashboardThemeJson),
                AllowAdminThemeOverride: settings?.AllowAdminThemeOverride ?? true,
                AllowedAdminSettingsJson: settings?.AllowedAdminSettingsJson,
                AuthPagesBrandingJson: isSafeMode ? null : settings?.AuthPagesBrandingJson,
                TermsOfServiceUrl: isSafeMode
                    ? systemDefaults?.DefaultTermsOfServiceUrl
                    : (settings?.TermsOfServiceUrl ?? systemDefaults?.DefaultTermsOfServiceUrl),
                PrivacyPolicyUrl: isSafeMode
                    ? systemDefaults?.DefaultPrivacyPolicyUrl
                    : (settings?.PrivacyPolicyUrl ?? systemDefaults?.DefaultPrivacyPolicyUrl),
                IsSafeMode: isSafeMode,
                DraftBrandingJson: null,
                SettingsVersion: settings?.SettingsVersion ?? 0,
                Mode: "my",
                PasswordPolicy: passwordPolicy,
                AuthenticationMode: settings?.AuthenticationMode
                    ?? Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
                AllowOwnerBreakGlassLocalLogin: settings?.AllowOwnerBreakGlassLocalLogin ?? true
            )
        );
    }
}

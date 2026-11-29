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
                    DraftBrandingJson: sysSettings?.DraftBrandingJson,
                    SettingsVersion: sysSettings?.SettingsVersion ?? 0,
                    Mode: "system",
                    PasswordPolicy: systemPolicy
                )
            );
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct);
        if (tenant == null)
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");

        var settings =
            tenant.Settings
            ?? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId.Value, ct);
        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(
            tenantId.Value,
            ct
        );
        return Result<PublicTenantBrandingDto>.Success(
            new PublicTenantBrandingDto(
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
                LoginBrandingJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.LoginBrandingJson,
                LoginTextOverridesJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.LoginTextOverridesJson,
                CustomFeaturesJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.CustomFeaturesJson,
                SlotConfigJson: settings?.IsSafeMode == true ? null : settings?.SlotConfigJson,
                DashboardThemeJson: settings?.DashboardThemeJson,
                AllowAdminThemeOverride: settings?.AllowAdminThemeOverride ?? true,
                AllowedAdminSettingsJson: settings?.AllowedAdminSettingsJson,
                AuthPagesBrandingJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.AuthPagesBrandingJson,
                TermsOfServiceUrl: settings?.TermsOfServiceUrl,
                PrivacyPolicyUrl: settings?.PrivacyPolicyUrl,
                IsSafeMode: settings?.IsSafeMode ?? false,
                DraftBrandingJson: settings?.DraftBrandingJson,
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

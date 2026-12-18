using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Services;

/// <summary>
/// Single authoritative projector for governed authentication and tenant branding responses (UX-DEC-07-C).
/// Guarantees strict field parity between unauthenticated pre-auth resolution (<c>GET /customization/resolve</c>)
/// and authenticated tenant branding reads (<c>GET /customization/branding</c>), zero draft leakage,
/// normalized readable colors, and fail-closed read sanitization of legacy JSON/URLs.
/// </summary>
internal static partial class GovernedAuthBrandingProjector
{
    /// <summary>
    /// Builds canonical SCRIPE platform default branding with zero draft fields and sanitized URLs/JSON.
    /// </summary>
    public static PublicTenantBrandingDto BuildPlatformDefaultBranding(
        SystemSettings? sys,
        string platformName,
        PasswordPolicyDto? passwordPolicy,
        string mode = "system"
    )
    {
        var companyName = SanitizeDisplayText(sys?.DefaultCompanyName);
        var resolvedName = SanitizeDisplayText(platformName)?.Trim() ?? "SCRIPE";
        var displayName = !string.IsNullOrWhiteSpace(companyName) ? companyName : resolvedName;
        var loginBrandingJson = SanitizePublishedObjectJson(
            sys?.LoginBrandingJson,
            nameof(SystemSettings.LoginBrandingJson),
            20000
        );
        var dashboardThemeJson = SanitizePublishedThemeJson(
            sys?.DashboardThemeJson,
            nameof(SystemSettings.DashboardThemeJson)
        );

        return new PublicTenantBrandingDto(
            TenantId: null,
            Name: resolvedName,
            CompanyName: companyName,
            LogoUrl: SanitizePublicUrl(sys?.DefaultLogoUrl),
            FaviconUrl: SanitizePublicUrl(sys?.DefaultFaviconUrl),
            PrimaryColor: TenantSettingsColorRules.NormalizeReadableHexColor(
                sys?.DefaultPrimaryColor
            ),
            SecondaryColor: TenantSettingsColorRules.NormalizeReadableHexColor(
                sys?.DefaultSecondaryColor
            ),
            LoginHeadline: SanitizeDisplayText(sys?.DefaultLoginHeadline),
            LoginSubtitle: SanitizeDisplayText(sys?.DefaultLoginSubtitle),
            IdentityProviderMode: "inherit",
            LoginBrandingJson: loginBrandingJson,
            LoginTextOverridesJson: null,
            CustomFeaturesJson: null,
            SlotConfigJson: SanitizePublishedObjectJson(
                sys?.SlotConfigJson,
                nameof(SystemSettings.SlotConfigJson),
                10000
            ),
            DashboardThemeJson: dashboardThemeJson,
            AllowAdminThemeOverride: true,
            AllowedAdminSettingsJson: null,
            AuthPagesBrandingJson: null,
            TermsOfServiceUrl: SanitizePublicUrl(sys?.DefaultTermsOfServiceUrl),
            PrivacyPolicyUrl: SanitizePublicUrl(sys?.DefaultPrivacyPolicyUrl),
            IsSafeMode: false,
            Status: null,
            StatusReason: null,
            DraftBrandingJson: null,
            SettingsVersion: sys?.SettingsVersion ?? 0,
            Mode: mode,
            PasswordPolicy: passwordPolicy,
            DisplayName: displayName,
            DarkLogoUrl: ExtractSafeDarkLogoUrl(loginBrandingJson),
            VerifiedDomain: null,
            GovernedThemeMode: ExtractGovernedThemeMode(dashboardThemeJson, loginBrandingJson)
        );
    }

    /// <summary>
    /// Builds published tenant branding with identical safe-mode, normalization, anti-draft-leak,
    /// and fail-closed sanitization rules for both public pre-auth and authenticated callers.
    /// </summary>
    public static PublicTenantBrandingDto BuildPublishedTenantBranding(
        Tenant tenant,
        TenantSettings? settings,
        SystemSettings? sys,
        string encryptedTenantId,
        PasswordPolicyDto? passwordPolicy,
        string mode,
        string? verifiedDomain = null,
        string? status = null,
        string? statusReason = null,
        string? page = null,
        bool includeAdminOverrideMetadata = false
    )
    {
        var isSafeMode = settings?.IsSafeMode == true;

        var companyName = SanitizeDisplayText(
            isSafeMode
                ? sys?.DefaultCompanyName
                : (settings?.CompanyName ?? sys?.DefaultCompanyName)
        );
        var safeTenantName = SanitizeDisplayText(tenant.Name)?.Trim() ?? "SCRIPE";
        var displayName = !string.IsNullOrWhiteSpace(companyName) ? companyName : safeTenantName;

        var loginBrandingJson = isSafeMode
            ? null
            : SanitizePublishedObjectJson(
                settings?.LoginBrandingJson ?? sys?.LoginBrandingJson,
                nameof(TenantSettings.LoginBrandingJson),
                20000
            );
        var authPagesBrandingJson = isSafeMode
            ? null
            : SanitizePublishedObjectJson(
                settings?.AuthPagesBrandingJson,
                nameof(TenantSettings.AuthPagesBrandingJson),
                15000
            );

        if (
            !string.IsNullOrWhiteSpace(page)
            && !string.Equals(page, "login", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(authPagesBrandingJson)
            && !string.IsNullOrWhiteSpace(loginBrandingJson)
        )
        {
            loginBrandingJson = MergeAndSanitizePageBranding(
                loginBrandingJson,
                authPagesBrandingJson,
                page
            );
        }

        var dashboardThemeJson = isSafeMode
            ? null
            : SanitizePublishedThemeJson(
                settings?.DashboardThemeJson ?? sys?.DashboardThemeJson,
                nameof(TenantSettings.DashboardThemeJson)
            );

        var slotConfigJson = isSafeMode
            ? null
            : SanitizePublishedObjectJson(
                settings?.SlotConfigJson ?? sys?.SlotConfigJson,
                nameof(TenantSettings.SlotConfigJson),
                10000
            );

        return new PublicTenantBrandingDto(
            TenantId: encryptedTenantId,
            Name: safeTenantName,
            CompanyName: companyName,
            LogoUrl: SanitizePublicUrl(
                isSafeMode ? sys?.DefaultLogoUrl : (settings?.LogoUrl ?? sys?.DefaultLogoUrl)
            ),
            FaviconUrl: SanitizePublicUrl(
                isSafeMode
                    ? sys?.DefaultFaviconUrl
                    : (settings?.FaviconUrl ?? sys?.DefaultFaviconUrl)
            ),
            PrimaryColor: TenantSettingsColorRules.NormalizeReadableHexColor(
                isSafeMode
                    ? sys?.DefaultPrimaryColor
                    : (settings?.PrimaryColor ?? sys?.DefaultPrimaryColor)
            ),
            SecondaryColor: TenantSettingsColorRules.NormalizeReadableHexColor(
                isSafeMode
                    ? sys?.DefaultSecondaryColor
                    : (settings?.SecondaryColor ?? sys?.DefaultSecondaryColor)
            ),
            LoginHeadline: SanitizeDisplayText(
                isSafeMode
                    ? sys?.DefaultLoginHeadline
                    : (settings?.LoginHeadline ?? sys?.DefaultLoginHeadline)
            ),
            LoginSubtitle: SanitizeDisplayText(
                isSafeMode
                    ? sys?.DefaultLoginSubtitle
                    : (settings?.LoginSubtitle ?? sys?.DefaultLoginSubtitle)
            ),
            IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
            LoginBrandingJson: loginBrandingJson,
            LoginTextOverridesJson: isSafeMode
                ? null
                : SanitizePublishedObjectJson(
                    settings?.LoginTextOverridesJson,
                    nameof(TenantSettings.LoginTextOverridesJson),
                    10000
                ),
            CustomFeaturesJson: isSafeMode
                ? null
                : SanitizePublishedObjectJson(
                    settings?.CustomFeaturesJson,
                    nameof(TenantSettings.CustomFeaturesJson),
                    5000
                ),
            SlotConfigJson: slotConfigJson,
            DashboardThemeJson: dashboardThemeJson,
            AllowAdminThemeOverride: !includeAdminOverrideMetadata
                || (settings?.AllowAdminThemeOverride ?? true),
            AllowedAdminSettingsJson: includeAdminOverrideMetadata
                ? settings?.AllowedAdminSettingsJson
                : null,
            AuthPagesBrandingJson: authPagesBrandingJson,
            TermsOfServiceUrl: SanitizePublicUrl(
                isSafeMode
                    ? sys?.DefaultTermsOfServiceUrl
                    : (settings?.TermsOfServiceUrl ?? sys?.DefaultTermsOfServiceUrl)
            ),
            PrivacyPolicyUrl: SanitizePublicUrl(
                isSafeMode
                    ? sys?.DefaultPrivacyPolicyUrl
                    : (settings?.PrivacyPolicyUrl ?? sys?.DefaultPrivacyPolicyUrl)
            ),
            IsSafeMode: isSafeMode,
            Status: status,
            StatusReason: statusReason,
            DraftBrandingJson: null,
            SettingsVersion: settings?.SettingsVersion ?? 0,
            Mode: mode,
            PasswordPolicy: passwordPolicy,
            AuthenticationMode: settings?.AuthenticationMode ?? TenantAuthenticationMode.Hybrid,
            AllowOwnerBreakGlassLocalLogin: settings?.AllowOwnerBreakGlassLocalLogin ?? true,
            DisplayName: displayName,
            DarkLogoUrl: isSafeMode ? null : ExtractSafeDarkLogoUrl(loginBrandingJson),
            VerifiedDomain: verifiedDomain,
            GovernedThemeMode: isSafeMode
                ? "system"
                : ExtractGovernedThemeMode(dashboardThemeJson, loginBrandingJson)
        );
    }
}

using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Application.Validation;

/// <summary>
/// Tenant customization and typed display-default field applier for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Applies validated and sanitized customization, branding, and typed display-default fields to <paramref name="settings"/>.
    /// </summary>
    internal static Error? ValidateAndApplyTenantCustomizationFields(
        TenantSettings settings,
        string? loginBrandingJson,
        string? dashboardThemeJson,
        string? allowedLayoutsJson,
        bool? allowAdminThemeOverride,
        string? allowedAdminSettingsJson,
        string? draftBrandingJson,
        string? draftDashboardThemeJson,
        string? loginTextOverridesJson,
        string? customFeaturesJson,
        string? slotConfigJson,
        string? authPagesBrandingJson,
        string? draftAuthPagesBrandingJson,
        string? termsOfServiceUrl,
        string? privacyPolicyUrl,
        string? defaultThemeMode = null,
        string? defaultLanguage = null,
        bool? defaultSidebarCollapsed = null,
        bool? allowUserPreferenceOverride = null,
        string? allowedUserPreferencePathsJson = null
    )
    {
        (string? Value, string Name, int MaxLength, Action<string?> Assign)[] objectFields =
        [
            (loginBrandingJson, nameof(settings.LoginBrandingJson), 20000, v =>
                settings.LoginBrandingJson = v
            ),
            (draftBrandingJson, nameof(settings.DraftBrandingJson), 20000, v =>
                settings.DraftBrandingJson = v
            ),
            (loginTextOverridesJson, nameof(settings.LoginTextOverridesJson), 10000, v =>
                settings.LoginTextOverridesJson = v
            ),
            (customFeaturesJson, nameof(settings.CustomFeaturesJson), 5000, v =>
                settings.CustomFeaturesJson = v
            ),
            (slotConfigJson, nameof(settings.SlotConfigJson), 10000, v =>
                settings.SlotConfigJson = v
            ),
            (authPagesBrandingJson, nameof(settings.AuthPagesBrandingJson), 15000, v =>
                settings.AuthPagesBrandingJson = v
            ),
            (draftAuthPagesBrandingJson, nameof(settings.DraftAuthPagesBrandingJson), 15000, v =>
                settings.DraftAuthPagesBrandingJson = v
            ),
        ];

        foreach (var field in objectFields)
        {
            if (
                ValidateAndApplyObjectJson(
                    field.Value,
                    field.Name,
                    field.MaxLength,
                    field.Assign
                ) is
                { } err
            )
            {
                return err;
            }
        }

        (string? Value, string Name, Action<string?> Assign)[] themeFields =
        [
            (dashboardThemeJson, nameof(settings.DashboardThemeJson), v =>
                settings.DashboardThemeJson = v
            ),
            (draftDashboardThemeJson, nameof(settings.DraftDashboardThemeJson), v =>
                settings.DraftDashboardThemeJson = v
            ),
        ];

        foreach (var field in themeFields)
        {
            if (ValidateAndApplyThemeJson(field.Value, field.Name, field.Assign) is { } err)
            {
                return err;
            }
        }

        if (defaultThemeMode != null)
        {
            var normalizedTheme = Services.TenantDisplayDefaultsHelper.NormalizeThemeMode(
                defaultThemeMode
            );
            if (normalizedTheme is null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid DefaultThemeMode. Allowed values: light, dark, system."
                );
            }

            settings.DefaultThemeMode = normalizedTheme;
        }

        if (defaultLanguage != null)
        {
            var normalizedLang = Services.TenantDisplayDefaultsHelper.NormalizeLanguage(
                defaultLanguage
            );
            if (normalizedLang is null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid DefaultLanguage. Allowed values: en, ar."
                );
            }

            settings.DefaultLanguage = normalizedLang;
        }

        if (defaultSidebarCollapsed.HasValue)
        {
            settings.DefaultSidebarCollapsed = defaultSidebarCollapsed.Value;
        }

        if (
            ValidateAndApplyStringArrayJson(
                allowedLayoutsJson,
                nameof(settings.AllowedLayoutsJson),
                5000,
                v => settings.AllowedLayoutsJson = v
            ) is
            { } layoutsErr
        )
        {
            return layoutsErr;
        }

        // Validate legacy allowlist first (if supplied) so invalid payloads always fail closed;
        // when the typed allowlist is also supplied, it takes precedence and mirrors to both columns.
        if (
            ValidateAndApplyAllowedAdminSettingsJson(
                allowedAdminSettingsJson,
                nameof(settings.AllowedAdminSettingsJson),
                5000,
                v =>
                {
                    settings.AllowedAdminSettingsJson = v;
                    settings.AllowedUserPreferencePathsJson = v;
                }
            ) is
            { } allowedAdminErr
        )
        {
            return allowedAdminErr;
        }

        if (
            ValidateAndApplyAllowedAdminSettingsJson(
                allowedUserPreferencePathsJson,
                nameof(settings.AllowedUserPreferencePathsJson),
                5000,
                v =>
                {
                    settings.AllowedUserPreferencePathsJson = v;
                    settings.AllowedAdminSettingsJson = v;
                }
            ) is
            { } allowedPathsErr
        )
        {
            return allowedPathsErr;
        }

        if (allowUserPreferenceOverride.HasValue)
        {
            settings.AllowUserPreferenceOverride = allowUserPreferenceOverride.Value;
            settings.AllowAdminThemeOverride = allowUserPreferenceOverride.Value;
        }
        else if (allowAdminThemeOverride.HasValue)
        {
            settings.AllowAdminThemeOverride = allowAdminThemeOverride.Value;
            settings.AllowUserPreferenceOverride = allowAdminThemeOverride.Value;
        }

        if (termsOfServiceUrl != null)
        {
            settings.TermsOfServiceUrl = termsOfServiceUrl;
        }

        if (privacyPolicyUrl != null)
        {
            settings.PrivacyPolicyUrl = privacyPolicyUrl;
        }

        return null;
    }
}

using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Application.Validation;

/// <summary>
/// Aggregate tenant customization field validation helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Validates and sanitizes an optional JSON object payload, invoking <paramref name="assign"/>
    /// with normalized canonical JSON when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyObjectJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeObjectJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional JSON array payload (including arrays of objects),
    /// invoking <paramref name="assign"/> when valid or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyArrayJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeArrayJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional <c>AllowedAdminSettingsJson</c> allowlist payload (array or <c>allowedPaths</c> object).
    /// </summary>
    public static Error? ValidateAndApplyAllowedAdminSettingsJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeAllowedAdminSettingsJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional JSON string-array allowlist payload, invoking
    /// <paramref name="assign"/> with normalized JSON when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyStringArrayJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeStringArrayJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Strictly validates and sanitizes a dashboard theme JSON payload, invoking
    /// <paramref name="assign"/> when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyThemeJson(
        string? input,
        string fieldName,
        Action<string?> assign,
        int maxLength = 20000
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = DashboardThemeJsonValidator.TryValidateStrict(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Applies validated and sanitized customization/branding JSON fields to <paramref name="settings"/>.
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
        string? privacyPolicyUrl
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
                return err;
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
                return err;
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
            return layoutsErr;

        if (
            ValidateAndApplyAllowedAdminSettingsJson(
                allowedAdminSettingsJson,
                nameof(settings.AllowedAdminSettingsJson),
                5000,
                v => settings.AllowedAdminSettingsJson = v
            ) is
            { } allowedAdminErr
        )
            return allowedAdminErr;

        if (allowAdminThemeOverride.HasValue)
            settings.AllowAdminThemeOverride = allowAdminThemeOverride.Value;
        if (termsOfServiceUrl != null)
            settings.TermsOfServiceUrl = termsOfServiceUrl;
        if (privacyPolicyUrl != null)
            settings.PrivacyPolicyUrl = privacyPolicyUrl;

        return null;
    }
}

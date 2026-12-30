using System.Text.Json;
using Identity.Application.Commands.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Fail-closed URL, text, JSON, dark-logo, theme-mode, and page-merge sanitization helpers
/// for <see cref="GovernedAuthBrandingProjector"/>.
/// </summary>
internal static partial class GovernedAuthBrandingProjector
{
    private static readonly HashSet<string> AllowedThemeModes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "light",
        "dark",
        "system",
    };

    private static string? SanitizePublicUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) && TenantSettingsUrlRules.IsSafePublicUrl(url)
            ? url.Trim()
            : null;

    private static string? SanitizeDisplayText(string? text) =>
        !string.IsNullOrWhiteSpace(text)
        && !BrandingJsonSanitizer.ContainsDangerousDisplayText(text, out _)
            ? text
            : null;

    private static string? SanitizePublishedObjectJson(
        string? json,
        string fieldName,
        int maxLength
    )
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        var normalized = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(json);
        var res = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
            normalized,
            fieldName,
            maxLength
        );
        return res.IsValid ? res.SanitizedJson : null;
    }

    private static string? SanitizePublishedThemeJson(string? json, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        var normalized = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(json);
        var res = DashboardThemeJsonValidator.TryValidateStrict(
            normalized,
            fieldName,
            maxLength: 20000
        );
        return res.IsValid ? res.SanitizedJson : null;
    }

    private static string? ExtractSafeDarkLogoUrl(string? loginBrandingJson)
    {
        if (string.IsNullOrWhiteSpace(loginBrandingJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(loginBrandingJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var key in new[] { "darkLogoUrl", "logoDarkUrl" })
            {
                if (
                    root.TryGetProperty(key, out var prop)
                    && prop.ValueKind == JsonValueKind.String
                )
                {
                    return SanitizePublicUrl(prop.GetString());
                }
            }

            if (
                root.TryGetProperty("assets", out var assets)
                && assets.ValueKind == JsonValueKind.Object
                && assets.TryGetProperty("darkLogoUrl", out var nested)
                && nested.ValueKind == JsonValueKind.String
            )
            {
                return SanitizePublicUrl(nested.GetString());
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string ExtractGovernedThemeMode(
        string? typedDefaultThemeMode,
        string? dashboardThemeJson,
        string? loginBrandingJson
    ) =>
        TenantDisplayDefaultsHelper.NormalizeThemeMode(typedDefaultThemeMode)
        ?? TryExtractAllowedThemeMode(dashboardThemeJson, "theme", "themeMode")
        ?? TryExtractAllowedThemeMode(loginBrandingJson, "themeMode", "defaultThemeMode")
        ?? "system";

    private static string? TryExtractAllowedThemeMode(string? json, params string[] propertyNames)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var name in propertyNames)
            {
                if (
                    doc.RootElement.TryGetProperty(name, out var prop)
                    && prop.ValueKind == JsonValueKind.String
                )
                {
                    var trimmed = prop.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(trimmed) && AllowedThemeModes.Contains(trimmed))
                    {
                        return trimmed.ToLowerInvariant();
                    }
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string MergeAndSanitizePageBranding(
        string loginBrandingJson,
        string authPagesJson,
        string page
    )
    {
        try
        {
            using var authPagesDoc = JsonDocument.Parse(authPagesJson);
            var root = authPagesDoc.RootElement;
            if (
                root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("pages", out var pagesEl)
                || pagesEl.ValueKind != JsonValueKind.Object
                || !pagesEl.TryGetProperty(page, out var pageEl)
                || pageEl.ValueKind != JsonValueKind.Object
                || !pageEl.TryGetProperty("overrides", out var overridesEl)
                || overridesEl.ValueKind != JsonValueKind.Object
            )
            {
                return loginBrandingJson;
            }

            using var targetDoc = JsonDocument.Parse(loginBrandingJson);
            if (targetDoc.RootElement.ValueKind != JsonValueKind.Object)
                return loginBrandingJson;
            var merged = new Dictionary<string, JsonElement>();
            foreach (var prop in targetDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();
            foreach (var prop in overridesEl.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            var serialized = JsonSerializer.Serialize(merged);
            var validated = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
                serialized,
                nameof(TenantSettings.LoginBrandingJson),
                20000
            );
            return validated.IsValid && validated.SanitizedJson is not null
                ? validated.SanitizedJson
                : loginBrandingJson;
        }
        catch (JsonException)
        {
            return loginBrandingJson;
        }
    }
}

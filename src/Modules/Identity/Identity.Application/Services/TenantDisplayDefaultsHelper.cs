using System.Text.Json;

namespace Identity.Application.Services;

/// <summary>
/// Shared typed tenant display-default and override-policy resolution helpers.
/// Prefers additive typed columns on <c>TenantSettings</c> and falls back cleanly to legacy
/// <c>DashboardThemeJson</c>, <c>AllowAdminThemeOverride</c>, and <c>AllowedAdminSettingsJson</c>
/// when typed columns have not yet been populated.
/// </summary>
internal static class TenantDisplayDefaultsHelper
{
    internal static readonly HashSet<string> AllowedThemeModes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "light",
        "dark",
        "system",
    };

    internal static readonly HashSet<string> AllowedLanguages = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "en",
        "ar",
    };

    internal static string? NormalizeThemeMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return AllowedThemeModes.Contains(trimmed) ? trimmed.ToLowerInvariant() : null;
    }

    internal static string? NormalizeLanguage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return AllowedLanguages.Contains(trimmed) ? trimmed.ToLowerInvariant() : null;
    }

    internal static string? ResolveThemeMode(string? typedThemeMode, string? dashboardThemeJson) =>
        NormalizeThemeMode(typedThemeMode) ?? TryExtractThemeMode(dashboardThemeJson);

    internal static string? ResolveLanguage(string? typedLanguage, string? dashboardThemeJson) =>
        NormalizeLanguage(typedLanguage) ?? TryExtractLanguage(dashboardThemeJson);

    internal static bool ResolveSidebarCollapsed(
        bool? typedSidebarCollapsed,
        string? dashboardThemeJson
    ) => typedSidebarCollapsed ?? TryExtractSidebarCollapsed(dashboardThemeJson) ?? false;

    internal static bool ResolveAllowUserPreferenceOverride(
        bool? typedOverride,
        bool legacyOverride
    ) => typedOverride ?? legacyOverride;

    internal static string? ResolveAllowedUserPreferencePathsJson(
        string? typedPathsJson,
        string? legacyPathsJson
    ) => !string.IsNullOrWhiteSpace(typedPathsJson) ? typedPathsJson : legacyPathsJson;

    internal static string? TryExtractThemeMode(string? json) =>
        TryExtractAllowedString(json, AllowedThemeModes, "theme", "themeMode");

    internal static string? TryExtractLanguage(string? json) =>
        TryExtractAllowedString(
            json,
            AllowedLanguages,
            "language",
            "defaultLanguage",
            "languageCode"
        );

    internal static bool? TryExtractSidebarCollapsed(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var name in new[] { "sidebarCollapsed", "defaultSidebarCollapsed" })
            {
                if (doc.RootElement.TryGetProperty(name, out var prop))
                {
                    if (prop.ValueKind == JsonValueKind.True)
                        return true;
                    if (prop.ValueKind == JsonValueKind.False)
                        return false;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    internal static string? TryExtractAllowedString(
        string? json,
        HashSet<string> allowedValues,
        params string[] propertyNames
    )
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
                    if (!string.IsNullOrEmpty(trimmed) && allowedValues.Contains(trimmed))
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
}

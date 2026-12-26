using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Validation;

/// <summary>
/// Shared enforcement helper validating <c>Identity.DashboardBuilder.AdminOverride.Enabled</c>,
/// <c>AllowAdminThemeOverride</c>, and path-based <c>AllowedAdminSettingsJson</c> rules (including
/// root array, documented <c>allowedPaths</c> object format, and nested dotted JSON paths) across
/// all administrator personalization writers.
/// </summary>
internal static class AdminSettingsOverridePolicyHelper
{
    internal static async Task<Error?> ValidateOverridePolicyAsync(
        Guid? targetTenantId,
        string? adminSettingsJson,
        IFeatureChecker? featureChecker,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (!targetTenantId.HasValue || targetTenantId.Value == Guid.Empty)
        {
            return null;
        }

        if (featureChecker is not null)
        {
            var overrideEnabled = await featureChecker.IsEnabledAsync(
                targetTenantId.Value,
                "Identity.DashboardBuilder.AdminOverride.Enabled",
                ct
            );
            if (!overrideEnabled)
            {
                return Error.Forbidden(
                    ErrorCodes.FeatureDisabled,
                    "Administrator theme override is not enabled for this tenant's edition."
                );
            }
        }

        if (tenantRepository is null)
        {
            return null;
        }

        var tenant = await tenantRepository.GetByIdWithSettingsReadOnlyAsync(
            targetTenantId.Value,
            ct
        );
        if (tenant?.Settings is not { } settings)
        {
            return null;
        }

        var allowOverride = Services.TenantDisplayDefaultsHelper.ResolveAllowUserPreferenceOverride(
            settings.AllowUserPreferenceOverride,
            settings.AllowAdminThemeOverride
        );
        if (!allowOverride)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Administrator theme override has been disabled by your organization."
            );
        }

        var effectiveAllowlist =
            Services.TenantDisplayDefaultsHelper.ResolveAllowedUserPreferencePathsJson(
                settings.AllowedUserPreferencePathsJson,
                settings.AllowedAdminSettingsJson
            );
        if (
            !string.IsNullOrWhiteSpace(adminSettingsJson)
            && !string.IsNullOrWhiteSpace(effectiveAllowlist)
            && !AreKeysPermittedByWhitelist(
                adminSettingsJson,
                effectiveAllowlist,
                out var disallowedKey
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                $"Setting '{disallowedKey}' is not allowed by your tenant's administrator override policy."
            );
        }

        return null;
    }

    internal static bool AreKeysPermittedByWhitelist(
        string adminSettingsJson,
        string allowedAdminSettingsJson,
        out string? disallowedKey
    )
    {
        disallowedKey = null;
        if (!TryParseWhitelist(allowedAdminSettingsJson, out var allowed, out var isEmptyAllowlist))
        {
            disallowedKey = "*";
            return false;
        }

        if (isEmptyAllowlist)
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(adminSettingsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                disallowedKey = "*";
                return false;
            }

            return CheckObjectPaths(doc.RootElement, string.Empty, allowed, out disallowedKey);
        }
        catch
        {
            disallowedKey = "*";
            return false;
        }
    }

    private static bool TryParseWhitelist(
        string allowedAdminSettingsJson,
        out HashSet<string> allowed,
        out bool isEmptyAllowlist
    )
    {
        allowed = new HashSet<string>(StringComparer.Ordinal);
        isEmptyAllowlist = false;
        try
        {
            using var allowDoc = JsonDocument.Parse(allowedAdminSettingsJson);
            JsonElement arrayElement;
            if (allowDoc.RootElement.ValueKind == JsonValueKind.Array)
            {
                arrayElement = allowDoc.RootElement;
            }
            else if (
                allowDoc.RootElement.ValueKind == JsonValueKind.Object
                && allowDoc.RootElement.TryGetProperty("allowedPaths", out var legacyPaths)
                && legacyPaths.ValueKind == JsonValueKind.Array
            )
            {
                arrayElement = legacyPaths;
            }
            else
            {
                return false;
            }

            if (arrayElement.GetArrayLength() == 0)
            {
                isEmptyAllowlist = true;
                return true;
            }

            foreach (var entry in arrayElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { } path)
                {
                    return false;
                }

                PreferencePathCanonicalizer.AddCanonicalAllowlistEntries(path, allowed);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool CheckObjectPaths(
        JsonElement obj,
        string prefix,
        HashSet<string> allowed,
        out string? disallowedKey
    )
    {
        disallowedKey = null;
        var hasAnyProperty = false;
        foreach (var prop in obj.EnumerateObject())
        {
            hasAnyProperty = true;
            var path = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
            if (allowed.Contains(path))
            {
                continue;
            }

            if (prop.Value.ValueKind == JsonValueKind.Object)
            {
                if (!CheckObjectPaths(prop.Value, path, allowed, out disallowedKey))
                {
                    return false;
                }
            }
            else
            {
                disallowedKey = path;
                return false;
            }
        }

        if (!hasAnyProperty && !string.IsNullOrEmpty(prefix) && !allowed.Contains(prefix))
        {
            disallowedKey = prefix;
            return false;
        }

        return true;
    }
}

using System.Text.Json;
using Core.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Application.Abstractions;

/// <summary>
/// Canonical runtime permission constants and fail-closed authorization helpers
/// for <see cref="PluginPermissionGrant"/> enforcement across plugin runtime endpoints and gateway calls.
/// </summary>
public static class PluginRuntimePermissions
{
    public const string ContextRead = "context.read";
    public const string DataStoreRead = "data_store.read";
    public const string DataStoreWrite = "data_store.write";
    public const string WebhooksSubscribe = "webhooks.subscribe";
    public const string GatewayInvoke = "gateway.invoke";

    /// <summary>
    /// Returns <see langword="true"/> when the installation is active, non-deleted,
    /// belongs to <paramref name="tenantId"/>, and holds a non-deleted grant for <paramref name="permission"/>.
    /// </summary>
    public static bool HasGrant(PluginInstallation? installation, Guid tenantId, string permission)
    {
        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != tenantId
            || installation.Status != InstallationStatus.Active
            || string.IsNullOrWhiteSpace(permission)
        )
        {
            return false;
        }

        return installation.PermissionGrants.Any(g =>
            !g.IsDeleted
            && g.TenantId == tenantId
            && string.Equals(g.Permission, permission, StringComparison.OrdinalIgnoreCase)
        );
    }

    /// <summary>
    /// Extracts active granted permission codes for a given tenant from an installation's grants collection.
    /// </summary>
    public static IReadOnlyList<string> GetActiveGrantedPermissions(
        PluginInstallation? installation,
        Guid tenantId
    )
    {
        if (installation is null || installation.IsDeleted || installation.TenantId != tenantId)
        {
            return Array.Empty<string>();
        }

        return installation
            .PermissionGrants.Where(g =>
                !g.IsDeleted && g.TenantId == tenantId && !string.IsNullOrWhiteSpace(g.Permission)
            )
            .Select(g => g.Permission.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Validates that a Tier 2 installation holds all permissions declared in its
    /// <see cref="PluginDefinition.ManifestJson"/>, or explicitly holds <see cref="GatewayInvoke"/>
    /// when a valid manifest declares no explicit permission list. Malformed manifests fail closed.
    /// </summary>
    public static bool HasRequiredGatewayGrants(
        PluginInstallation? installation,
        Guid tenantId,
        out IReadOnlyList<string> missingPermissions
    )
    {
        missingPermissions = Array.Empty<string>();

        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != tenantId
            || installation.Status != InstallationStatus.Active
        )
        {
            return false;
        }

        if (
            !TryExtractManifestDeclaredPermissions(
                installation.PluginDefinition?.ManifestJson,
                out var declared
            )
        )
        {
            missingPermissions = new[] { GatewayInvoke };
            return false;
        }

        var grantedSet = GetActiveGrantedPermissions(installation, tenantId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var required = declared.Count > 0 ? declared : new[] { GatewayInvoke };
        var missing = required.Where(p => !grantedSet.Contains(p)).ToList();
        if (missing.Count > 0)
        {
            missingPermissions = missing;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Parses <c>permissions</c> or <c>requiredPermissions</c> string arrays from plugin manifest JSON.
    /// Returns <see langword="false"/> on malformed JSON, non-object roots, or invalid permission array elements.
    /// </summary>
    public static bool TryExtractManifestDeclaredPermissions(
        string? manifestJson,
        out IReadOnlyList<string> permissions
    )
    {
        permissions = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(manifestJson))
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(manifestJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var results = new List<string>();
            foreach (var propertyName in new[] { "permissions", "requiredPermissions" })
            {
                if (!doc.RootElement.TryGetProperty(propertyName, out var arr))
                {
                    continue;
                }

                if (arr.ValueKind != JsonValueKind.Array)
                {
                    return false;
                }

                foreach (var item in arr.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        return false;
                    }

                    var val = item.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        results.Add(val);
                    }
                }
            }

            permissions = results.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when the current caller presented a plugin-scoped JWT.
    /// </summary>
    public static bool IsPluginTokenPrincipal(ICurrentUser? currentUser)
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
        {
            return false;
        }

        return string.Equals(
                currentUser.GetClaim("plugin_token"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                currentUser.GetClaim("scope"),
                "plugin-api",
                StringComparison.OrdinalIgnoreCase
            );
    }

    /// <summary>
    /// Resolves the calling plugin installation ID from <c>installation_id</c> claim or <see cref="ICurrentUser.Id"/>.
    /// </summary>
    public static Guid? ResolvePluginInstallationId(ICurrentUser? currentUser)
    {
        if (currentUser is null)
        {
            return null;
        }

        var claim = currentUser.GetClaim("installation_id");
        if (Guid.TryParse(claim, out var fromClaim) && fromClaim != Guid.Empty)
        {
            return fromClaim;
        }

        return currentUser.Id is { } id && id != Guid.Empty ? id : null;
    }
}

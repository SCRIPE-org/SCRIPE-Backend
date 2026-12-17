using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Core.Domain.Abstractions;

namespace Identity.Application.Services;

/// <summary>
/// Builds and parses sanitized before/after JSON snapshots for <see cref="Identity.Domain.Entities.SettingsAuditLog"/>
/// entries while enforcing <see cref="AuditRedactedAttribute"/> exclusion and recursive secret scrubbing.
/// </summary>
internal static partial class SettingsAuditSnapshotHelper
{
    internal const int CurrentSchemaVersion = 1;
    internal const string RedactedPlaceholder = "[REDACTED]";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
    };

    /// <summary>
    /// Builds a sanitized JSON snapshot for live tenant or system branding settings.
    /// </summary>
    public static string BuildPublishedBrandingSnapshot(
        string scope,
        string? loginBrandingJson,
        string? authPagesBrandingJson = null,
        string? dashboardThemeJson = null,
        bool includeAuthPagesField = false,
        bool includeDashboardThemeField = false
    )
    {
        var root = new JsonObject
        {
            ["_schemaVersion"] = CurrentSchemaVersion,
            ["scope"] = scope,
            ["loginBrandingJson"] = ParseAndSanitizeJsonNode(loginBrandingJson),
        };

        if (includeAuthPagesField || authPagesBrandingJson is not null)
        {
            root["authPagesBrandingJson"] = ParseAndSanitizeJsonNode(authPagesBrandingJson);
        }

        if (includeDashboardThemeField || dashboardThemeJson is not null)
        {
            root["dashboardThemeJson"] = ParseAndSanitizeJsonNode(dashboardThemeJson);
        }

        return root.ToJsonString(SerializerOptions);
    }

    /// <summary>
    /// Builds a sanitized JSON snapshot for draft branding settings (explicitly preserving null values when cleared).
    /// </summary>
    public static string BuildDraftBrandingSnapshot(
        string scope,
        string? draftBrandingJson,
        string? draftAuthPagesBrandingJson = null,
        string? draftDashboardThemeJson = null,
        bool includeAuthPagesField = false,
        bool includeDashboardThemeField = false
    )
    {
        var root = new JsonObject
        {
            ["_schemaVersion"] = CurrentSchemaVersion,
            ["scope"] = scope,
            ["draftBrandingJson"] = ParseAndSanitizeJsonNode(draftBrandingJson),
        };

        if (includeAuthPagesField || draftAuthPagesBrandingJson is not null)
        {
            root["draftAuthPagesBrandingJson"] = ParseAndSanitizeJsonNode(
                draftAuthPagesBrandingJson
            );
        }

        if (includeDashboardThemeField || draftDashboardThemeJson is not null)
        {
            root["draftDashboardThemeJson"] = ParseAndSanitizeJsonNode(draftDashboardThemeJson);
        }

        return root.ToJsonString(SerializerOptions);
    }

    /// <summary>
    /// Builds a sanitized JSON snapshot representing tenant safe-mode toggle state.
    /// </summary>
    public static string BuildSafeModeSnapshot(bool isSafeMode, string? reason = null)
    {
        var root = new JsonObject
        {
            ["_schemaVersion"] = CurrentSchemaVersion,
            ["scope"] = "tenant",
            ["isSafeMode"] = isSafeMode,
        };

        if (!string.IsNullOrWhiteSpace(reason))
        {
            root["reason"] = reason.Trim();
        }

        return root.ToJsonString(SerializerOptions);
    }

    /// <summary>
    /// Builds a sanitized JSON snapshot of scalar properties on an arbitrary settings/entity instance,
    /// automatically omitting properties annotated with <see cref="AuditRedactedAttribute"/> or sensitive names
    /// and recursively scrubbing nested JSON string payloads.
    /// </summary>
    public static string BuildSanitizedEntitySnapshot<T>(T entity)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        var root = new JsonObject
        {
            ["_schemaVersion"] = CurrentSchemaVersion,
            ["entityType"] = typeof(T).Name,
        };

        var properties = typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .OrderBy(p => p.Name, StringComparer.Ordinal);

        foreach (var prop in properties)
        {
            if (prop.IsDefined(typeof(AuditRedactedAttribute), inherit: true))
            {
                continue;
            }

            if (IsSensitiveKey(prop.Name))
            {
                continue;
            }

            if (!IsScalarOrNullableScalar(prop.PropertyType))
            {
                continue;
            }

            var value = prop.GetValue(entity);
            if (value is string rawStr)
            {
                root[prop.Name] = prop.Name.EndsWith("Json", StringComparison.OrdinalIgnoreCase)
                    ? ParseAndSanitizeJsonNode(rawStr)
                    : JsonValue.Create(rawStr);
            }
            else if (value is null)
            {
                root[prop.Name] = null;
            }
            else
            {
                root[prop.Name] = JsonSerializer.SerializeToNode(value, SerializerOptions);
            }
        }

        return root.ToJsonString(SerializerOptions);
    }

    /// <summary>
    /// Parses a stored <see cref="Identity.Domain.Entities.SettingsAuditLog.PreviousValueJson"/> snapshot
    /// for rollback, supporting both schema-versioned structured snapshots and legacy raw <c>LoginBrandingJson</c> strings.
    /// </summary>
    public static RollbackBrandingSnapshot ParseForRollback(string? previousValueJson)
    {
        if (string.IsNullOrWhiteSpace(previousValueJson))
        {
            return new RollbackBrandingSnapshot(
                HasStructuredSnapshot: false,
                HasLoginBranding: true,
                LoginBrandingJson: null,
                HasAuthPagesBranding: false,
                AuthPagesBrandingJson: null,
                HasDashboardTheme: false,
                DashboardThemeJson: null
            );
        }

        try
        {
            var node = ParseJsonNodeLastWins(previousValueJson);
            if (node is JsonObject obj && obj.ContainsKey("_schemaVersion"))
            {
                SanitizeJsonNodeInPlace(obj);

                var hasLogin = obj.TryGetPropertyValue("loginBrandingJson", out var loginNode);
                var hasAuthPages = obj.TryGetPropertyValue(
                    "authPagesBrandingJson",
                    out var authPagesNode
                );
                var hasDashboard = obj.TryGetPropertyValue(
                    "dashboardThemeJson",
                    out var dashboardNode
                );

                // Fallback for Draft-only history snapshots if an operator targets a Reset/Discard version.
                if (!hasLogin && obj.TryGetPropertyValue("draftBrandingJson", out var draftNode))
                {
                    hasLogin = true;
                    loginNode = draftNode;
                }

                return new RollbackBrandingSnapshot(
                    HasStructuredSnapshot: true,
                    HasLoginBranding: hasLogin,
                    LoginBrandingJson: SerializeExtractedField(loginNode),
                    HasAuthPagesBranding: hasAuthPages,
                    AuthPagesBrandingJson: SerializeExtractedField(authPagesNode),
                    HasDashboardTheme: hasDashboard,
                    DashboardThemeJson: SerializeExtractedField(dashboardNode)
                );
            }
        }
        catch (JsonException)
        {
            // Fall back to legacy string preservation when non-JSON legacy content is stored.
        }

        return new RollbackBrandingSnapshot(
            HasStructuredSnapshot: false,
            HasLoginBranding: true,
            LoginBrandingJson: SanitizeRawJsonString(previousValueJson),
            HasAuthPagesBranding: false,
            AuthPagesBrandingJson: null,
            HasDashboardTheme: false,
            DashboardThemeJson: null
        );
    }

    internal sealed record RollbackBrandingSnapshot(
        bool HasStructuredSnapshot,
        bool HasLoginBranding,
        string? LoginBrandingJson,
        bool HasAuthPagesBranding,
        string? AuthPagesBrandingJson,
        bool HasDashboardTheme,
        string? DashboardThemeJson
    );
}

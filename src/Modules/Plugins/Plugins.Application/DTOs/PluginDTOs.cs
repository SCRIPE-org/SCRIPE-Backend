using Plugins.Domain.Enums;

namespace Plugins.Application.DTOs;

/// <summary>Full detail response for a plugin definition, including metadata and endpoint URLs.</summary>
public record PluginDefinitionResponse(
    string Id,
    string Key,
    string Name,
    string NameAr,
    string Description,
    string DescriptionAr,
    PluginTier Tier,
    PluginStatus Status,
    PluginScope Scope,
    string? IconUrl,
    int? ColorHue,
    double? ColorChroma,
    string? WorkspaceKey,
    string ManifestJson,
    string? BaseUrl,
    string? FrontendUrl,
    DateTime CreatedAt
);

/// <summary>Detailed response for a tenant's plugin installation, including health status.</summary>
public record PluginInstallationResponse(
    string Id,
    string PluginDefinitionId,
    string PluginKey,
    string PluginName,
    string PluginNameAr,
    string? IconUrl,
    /// <summary>
    /// The frontend URL of the plugin app (served by the plugin host).
    /// Used by the PluginFrame SDK to load the plugin's own UI inside an iframe.
    /// Sourced from PluginDefinition.FrontendUrl.
    /// </summary>
    string? FrontendUrl,
    InstallationStatus Status,
    string? SettingsJson,
    DateTime InstalledAt,
    bool HealthCheckPassing,
    DateTime? LastHealthCheckAt
);

/// <summary>Lightweight catalog item for marketplace browsing, including installation status for the requesting tenant.</summary>
public record PluginCatalogItemResponse(
    string Id,
    string Key,
    string Name,
    string NameAr,
    string Description,
    string DescriptionAr,
    PluginTier Tier,
    string? IconUrl,
    int? ColorHue,
    double? ColorChroma,
    string ManifestJson,
    bool IsInstalled
);

/// <summary>Request body for installing a plugin into a tenant.</summary>
public record InstallPluginRequest(string PluginDefinitionId, string? SettingsJson);

/// <summary>Request body for registering a new plugin definition.</summary>
public record RegisterPluginDefinitionRequest(
    string Key,
    string Name,
    string NameAr,
    string Description,
    string DescriptionAr,
    PluginTier Tier,
    PluginScope Scope,
    string ManifestJson,
    string? IconUrl,
    int? ColorHue,
    double? ColorChroma,
    string? WorkspaceKey,
    string? AssemblyName,
    string? EntryPointType,
    string? BaseUrl,
    string? FrontendUrl,
    string? WebhookUrl,
    string? DeveloperTenantId
);

/// <summary>Request body for updating plugin settings.</summary>
public record UpdatePluginSettingsRequest(string SettingsJson) { public byte[]? RowVersion { get; set; } }

/// <summary>
/// Request body for updating all mutable fields of a plugin definition.
/// The plugin Key is immutable and cannot be changed after registration.
/// </summary>
public record UpdatePluginDefinitionRequest(
    string Name,
    string NameAr,
    string Description,
    string DescriptionAr,
    PluginTier Tier,
    PluginScope Scope,
    string ManifestJson,
    string? IconUrl,
    int? ColorHue,
    double? ColorChroma,
    string? WorkspaceKey,
    string? AssemblyName,
    string? EntryPointType,
    string? BaseUrl,
    string? FrontendUrl,
    string? WebhookUrl
)
{ public byte[]? RowVersion { get; set; } }

/// <summary>Response for a single data store entry within a plugin's namespace.</summary>
public record PluginDataEntryResponse(
    string Id,
    string Namespace,
    string Key,
    string ValueJson,
    long ValueSizeBytes,
    DateTime CreatedAt
);

/// <summary>
/// Response DTO for a plugin execution log entry.
/// Prevents domain entity leakage by exposing only API-safe fields.
/// Navigation properties and internal EF state are excluded.
/// </summary>
public record PluginExecutionLogResponse(
    string Id,
    string PluginInstallationId,
    string TenantId,
    string Endpoint,
    string HttpMethod,
    int? HttpStatusCode,
    int DurationMs,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime ExecutedAt
);

// ═══════════════════════════════════════════════════════════════
//  H-05: INLINE REQUEST/RESPONSE DTOs MOVED FROM CONTROLLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Request body for upgrading a plugin to a new version.
/// TenantId is resolved from the JWT claim — not included in the body.
/// </summary>
/// <param name="NewVersionId">The target version to upgrade to.</param>
public record UpgradePluginRequest(string NewVersionId);

/// <summary>
/// Request body for subscribing a plugin to a platform event.
/// TenantId is resolved from the JWT claim — not included in the body.
/// </summary>
/// <param name="InstallationId">The installation subscribing to events.</param>
/// <param name="EventType">The event type key (from webhook catalog).</param>
/// <param name="CallbackUrl">The URL to receive event payloads.</param>
public record SubscribeWebhookRequest(string InstallationId, string EventType, string CallbackUrl);

/// <summary>
/// Request body for setting a data store entry.
/// TenantId is resolved from the JWT claim — not included in the body.
/// </summary>
/// <param name="ValueJson">JSON string value to store.</param>
public record SetPluginDataRequest(string ValueJson);

/// <summary>
/// Request body for the plugin token exchange endpoint.
/// Contains the raw API key and the installation ID it was issued for.
/// </summary>
/// <param name="ApiKey">The raw plugin API key (will be hashed server-side for lookup).</param>
/// <param name="InstallationId">The plugin installation ID this key was issued for.</param>
public record TokenExchangeRequest(string ApiKey, string InstallationId);

/// <summary>
/// Response body from the plugin token exchange endpoint.
/// Contains a signed JWT and metadata for the plugin SDK.
/// </summary>
/// <param name="AccessToken">Signed JWT string for subsequent API calls.</param>
/// <param name="TokenType">Always "Bearer".</param>
/// <param name="ExpiresIn">Token lifetime in seconds (3600 = 1 hour).</param>
/// <param name="TenantId">The tenant ID this token is scoped to.</param>
/// <param name="InstallationId">The installation ID this token is scoped to.</param>
public record TokenExchangeResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    string TenantId,
    string InstallationId
);

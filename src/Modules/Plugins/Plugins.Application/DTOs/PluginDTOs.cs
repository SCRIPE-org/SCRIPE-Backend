using Plugins.Domain.Enums;

namespace Plugins.Application.DTOs;

/// <summary>Full detail response for a plugin definition, including metadata and endpoint URLs.</summary>
public record PluginDefinitionResponse(
    Guid Id,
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
    Guid Id,
    Guid PluginDefinitionId,
    string PluginKey,
    string PluginName,
    string PluginNameAr,
    string? IconUrl,
    InstallationStatus Status,
    string? SettingsJson,
    DateTime InstalledAt,
    bool HealthCheckPassing,
    DateTime? LastHealthCheckAt
);

/// <summary>Lightweight catalog item for marketplace browsing, including installation status for the requesting tenant.</summary>
public record PluginCatalogItemResponse(
    Guid Id,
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
public record InstallPluginRequest(Guid PluginDefinitionId, string? SettingsJson);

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
);

/// <summary>Response for a single data store entry within a plugin's namespace.</summary>
public record PluginDataEntryResponse(
    Guid Id,
    string Namespace,
    string Key,
    string ValueJson,
    long ValueSizeBytes,
    DateTime CreatedAt
);

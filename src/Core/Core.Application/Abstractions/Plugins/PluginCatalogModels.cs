namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Cross-module DTO representing a plugin's core definition details.
/// Used by the Marketplace module to read plugin metadata without direct entity references.
/// </summary>
public record PluginCatalogInfo(
    Guid PluginDefinitionId,
    string Name,
    string SystemName,
    string? Description,
    string Publisher,
    string TrustTier,
    DateTime CreatedAt
);

/// <summary>
/// Cross-module DTO representing a specific plugin version details.
/// </summary>
public record PluginVersionInfo(
    Guid PluginVersionId,
    Guid PluginDefinitionId,
    string VersionNumber,
    string MinPlatformVersion,
    string? ReleaseNotes,
    bool IsActive,
    DateTime PublishedAt
);

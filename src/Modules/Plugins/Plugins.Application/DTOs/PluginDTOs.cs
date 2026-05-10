using Plugins.Domain.Enums;

namespace Plugins.Application.DTOs;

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

public record InstallPluginRequest(Guid PluginDefinitionId, string? SettingsJson);

public record PluginDataEntryResponse(
    Guid Id,
    string Namespace,
    string Key,
    string ValueJson,
    long ValueSizeBytes,
    DateTime CreatedAt
);

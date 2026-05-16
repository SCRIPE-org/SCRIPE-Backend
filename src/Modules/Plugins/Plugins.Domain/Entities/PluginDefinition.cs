using Core.Domain.Primitives;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Entities;

/// <summary>
/// Core entity representing a registered plugin in the platform.
/// Contains metadata (name, description, icon), configuration (manifest, tier, scope),
/// and developer association. Supports both Tier 1 (embedded .NET assembly) and
/// Tier 2 (external HTTP service) plugin architectures.
/// </summary>
public class PluginDefinition : AuditableEntity<Guid>
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionAr { get; set; } = string.Empty;
    public PluginTier Tier { get; set; }
    public PluginStatus Status { get; set; } = PluginStatus.Draft;
    public PluginScope Scope { get; set; } = PluginScope.Tenant;
    public Guid? DeveloperTenantId { get; set; }
    public string ManifestJson { get; set; } = "{}";
    public string? IconUrl { get; set; }
    public string? ScreenshotsJson { get; set; }
    public int? ColorHue { get; set; }
    public double? ColorChroma { get; set; }
    public string? WorkspaceKey { get; set; }

    // Tier 1 specific
    public string? AssemblyName { get; set; }
    public string? EntryPointType { get; set; }

    // Tier 2 specific
    public string? BaseUrl { get; set; }
    public string? FrontendUrl { get; set; }
    public string? WebhookUrl { get; set; }

    public virtual ICollection<PluginVersion> Versions { get; set; } = [];
    public virtual ICollection<PluginInstallation> Installations { get; set; } = [];
}

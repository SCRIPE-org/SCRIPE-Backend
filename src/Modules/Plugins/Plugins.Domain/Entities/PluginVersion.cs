using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Represents a specific release version of a <see cref="PluginDefinition"/>.
/// Tracks version number, release notes (bilingual), manifest snapshot, and
/// whether this is the latest active version. Each installation pins to a specific version.
/// </summary>
public class PluginVersion : AuditableEntity<Guid>
{
    public Guid PluginDefinitionId { get; set; }
    public string Version { get; set; } = string.Empty;
    public string? ReleaseNotes { get; set; }
    public string? ReleaseNotesAr { get; set; }
    public string ManifestJson { get; set; } = "{}";
    public bool IsLatest { get; set; }
    public DateTime ReleasedAt { get; set; }

    public virtual PluginDefinition PluginDefinition { get; set; } = null!;
    public virtual ICollection<PluginInstallation> Installations { get; set; } = [];
}

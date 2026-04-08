using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// A project template that can be browsed and scaffolded.
/// Templates are contributed by the community or marked as official.
/// </summary>
public class ProjectTemplate : AuditableEntity<Guid>
{
    /// <summary>
    /// Template display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Template description explaining what it scaffolds.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Category for filtering (e.g., "SaaS", "E-Commerce", "CRM", "Healthcare").
    /// </summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// Template manifest JSON (entities, properties, module structure).
    /// </summary>
    public string ManifestJson { get; set; } = "{}";

    /// <summary>
    /// Source URL for the template (Git repository or download link).
    /// </summary>
    public string? SourceUrl { get; set; }

    /// <summary>
    /// Whether this is an officially maintained template.
    /// </summary>
    public bool IsOfficial { get; set; } = false;

    /// <summary>
    /// Comma-separated tags for search (e.g., "payments,invoicing,multi-tenant").
    /// </summary>
    public string Tags { get; set; } = string.Empty;

    /// <summary>
    /// Total number of times this template has been scaffolded.
    /// </summary>
    public int Downloads { get; set; } = 0;

    /// <summary>
    /// Average rating (1.0-5.0).
    /// </summary>
    public double? AverageRating { get; set; }

    /// <summary>
    /// Template author or organization.
    /// </summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>
    /// Semantic version of the template.
    /// </summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>
    /// Preview image URL.
    /// </summary>
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// Minimum NEXORA platform version required.
    /// </summary>
    public string? MinPlatformVersion { get; set; }
}

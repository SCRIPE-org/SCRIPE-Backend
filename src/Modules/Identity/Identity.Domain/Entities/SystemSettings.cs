using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Platform-wide system settings — defaults, layout catalog, slot registry.
/// Singleton entity (one row). Managed by system admins only.
/// </summary>
public class SystemSettings : AuditableEntity<Guid>
{
    /// <summary>
    /// Platform default theme configuration (colors, tokens, component styles).
    /// Layer 2 in the 4-layer merge engine. Contains _schemaVersion.
    /// </summary>
    [MaxLength(20000)]
    public string? DefaultThemeJson { get; set; }

    /// <summary>
    /// Available layouts catalog with edition requirements and metadata.
    /// JSON array of layout definitions.
    /// </summary>
    [MaxLength(20000)]
    public string? LayoutCatalogJson { get; set; }

    /// <summary>
    /// Platform-defined slot registry — declares available slots per layout.
    /// Each layout maps to an array of slot definitions (id, accepts, maxItems).
    /// Slots are platform-defined only; tenants cannot create new slots.
    /// </summary>
    [MaxLength(20000)]
    public string? SlotRegistryJson { get; set; }
}

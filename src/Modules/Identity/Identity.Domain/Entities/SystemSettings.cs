using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Platform-wide system settings — defaults, layout catalog, slot registry,
/// and default login branding. Singleton entity (one row). Managed by system admins only.
/// Tenants without their own branding inherit these defaults.
/// </summary>
public class SystemSettings : AuditableEntity<Guid>, IConcurrencyAwareEntity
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

    // ===== DEFAULT LOGIN BRANDING (inherited by tenants without custom branding) =====

    /// <summary>
    /// Default login branding JSON (layout, tokens, design system).
    /// Tenants without their own LoginBrandingJson inherit this.
    /// </summary>
    [MaxLength(20000)]
    public string? LoginBrandingJson { get; set; }

    /// <summary>
    /// Default slot configuration for login page blocks.
    /// Tenants without their own SlotConfigJson inherit this.
    /// </summary>
    [MaxLength(10000)]
    public string? SlotConfigJson { get; set; }

    /// <summary>
    /// Unpublished draft of system-level login branding changes.
    /// </summary>
    [MaxLength(20000)]
    public string? DraftBrandingJson { get; set; }

    /// <summary>
    /// Default company name shown on login page when tenant has none.
    /// </summary>
    [MaxLength(200)]
    public string? DefaultCompanyName { get; set; }

    /// <summary>
    /// Default logo URL for login page when tenant has none.
    /// </summary>
    [MaxLength(500)]
    public string? DefaultLogoUrl { get; set; }

    /// <summary>
    /// Default favicon URL when tenant has none.
    /// </summary>
    [MaxLength(500)]
    public string? DefaultFaviconUrl { get; set; }

    /// <summary>
    /// Default login page headline when tenant has none.
    /// </summary>
    [MaxLength(200)]
    public string? DefaultLoginHeadline { get; set; }

    /// <summary>
    /// Default login page subtitle when tenant has none.
    /// </summary>
    [MaxLength(500)]
    public string? DefaultLoginSubtitle { get; set; }

    /// <summary>
    /// Default primary theme color (hex) when tenant has none.
    /// </summary>
    [MaxLength(20)]
    public string? DefaultPrimaryColor { get; set; }

    /// <summary>
    /// Default secondary theme color (hex) when tenant has none.
    /// </summary>
    [MaxLength(20)]
    public string? DefaultSecondaryColor { get; set; }

    /// <summary>
    /// Default Terms of Service URL when tenant has none.
    /// </summary>
    [MaxLength(500)]
    public string? DefaultTermsOfServiceUrl { get; set; }

    /// <summary>
    /// Default Privacy Policy URL when tenant has none.
    /// </summary>
    [MaxLength(500)]
    public string? DefaultPrivacyPolicyUrl { get; set; }

    /// <summary>
    /// Default dashboard theme JSON when tenant has none.
    /// </summary>
    [MaxLength(20000)]
    public string? DashboardThemeJson { get; set; }

    /// <summary>
    /// Unpublished draft of system-level dashboard theme changes.
    /// Auto-saved by studio. Applied to DashboardThemeJson on publish. Cleared on publish or discard.
    /// </summary>
    [MaxLength(20000)]
    public string? DraftDashboardThemeJson { get; set; }

    /// <summary>
    /// Optimistic concurrency version. Incremented on every publish.
    /// </summary>
    public int SettingsVersion { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}

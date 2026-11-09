namespace Identity.Application.DTOs.Tenant;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SYSTEM SETTINGS DTO
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>System-level customization settings response.</summary>
/// <summary>
/// Represents the SystemSettingsResponse type.
/// </summary>
public record SystemSettingsResponse
{
    public string? DefaultThemeJson { get; init; }
    public string? LayoutCatalogJson { get; init; }
    public string? SlotRegistryJson { get; init; }

    // Login branding defaults
    public string? LoginBrandingJson { get; init; }
    public string? SlotConfigJson { get; init; }
    public string? DraftBrandingJson { get; init; }
    public string? DefaultCompanyName { get; init; }
    public string? DefaultLogoUrl { get; init; }
    public string? DefaultFaviconUrl { get; init; }
    public string? DefaultLoginHeadline { get; init; }
    public string? DefaultLoginSubtitle { get; init; }
    public string? DefaultPrimaryColor { get; init; }
    public string? DefaultSecondaryColor { get; init; }
    public string? DefaultTermsOfServiceUrl { get; init; }
    public string? DefaultPrivacyPolicyUrl { get; init; }
    public string? DashboardThemeJson { get; init; }
    public int SettingsVersion { get; init; }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// ADMIN SETTINGS DTO
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Per-admin personal settings response.</summary>
/// <summary>
/// Represents the AdminSettingsResponse type.
/// </summary>
public record AdminSettingsResponse
{
    public string? AdminSettingsJson { get; init; }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SETTINGS AUDIT LOG ENTRY
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>A single entry in the settings version history.</summary>
/// <summary>
/// Represents the SettingsAuditLogEntry type.
/// </summary>
public record SettingsAuditLogEntry
{
    public int VersionNumber { get; init; }
    public string ChangeType { get; init; } = string.Empty;
    public string? ChangedByAdminName { get; init; }
    public DateTime ChangedAt { get; init; }
}

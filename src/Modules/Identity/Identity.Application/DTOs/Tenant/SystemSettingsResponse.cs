namespace Identity.Application.DTOs.Tenant;

/// <summary>System-level customization settings response.</summary>
public record SystemSettingsResponse
{
    /// <summary>Gets the default dashboard theme JSON configuration for new tenants.</summary>
    public string? DefaultThemeJson { get; init; }

    /// <summary>Gets the platform catalog of available dashboard layouts as JSON.</summary>
    public string? LayoutCatalogJson { get; init; }

    /// <summary>Gets the registry of customizable login and portal UI slots as JSON.</summary>
    public string? SlotRegistryJson { get; init; }

    // Login branding defaults
    /// <summary>Gets the serialized login page visual branding JSON payload.</summary>
    public string? LoginBrandingJson { get; init; }

    /// <summary>Gets the serialized slot configuration JSON payload.</summary>
    public string? SlotConfigJson { get; init; }

    /// <summary>Gets the serialized unpublished draft login branding JSON payload.</summary>
    public string? DraftBrandingJson { get; init; }

    /// <summary>Gets the platform-wide default company display name.</summary>
    public string? DefaultCompanyName { get; init; }

    /// <summary>Gets the platform-wide default logo image URL.</summary>
    public string? DefaultLogoUrl { get; init; }

    /// <summary>Gets the platform-wide default favicon URL.</summary>
    public string? DefaultFaviconUrl { get; init; }

    /// <summary>Gets the platform-wide default login page headline text.</summary>
    public string? DefaultLoginHeadline { get; init; }

    /// <summary>Gets the platform-wide default login page subtitle text.</summary>
    public string? DefaultLoginSubtitle { get; init; }

    /// <summary>Gets the platform-wide default primary brand color.</summary>
    public string? DefaultPrimaryColor { get; init; }

    /// <summary>Gets the platform-wide default secondary brand color.</summary>
    public string? DefaultSecondaryColor { get; init; }

    /// <summary>Gets the platform-wide default Terms of Service link URL.</summary>
    public string? DefaultTermsOfServiceUrl { get; init; }

    /// <summary>Gets the platform-wide default Privacy Policy link URL.</summary>
    public string? DefaultPrivacyPolicyUrl { get; init; }

    /// <summary>Gets the serialized dashboard theme tokens JSON payload.</summary>
    public string? DashboardThemeJson { get; init; }

    /// <summary>Gets the monotonic concurrency and audit version number of the settings.</summary>
    public int SettingsVersion { get; init; }

    /// <summary>Gets the optimistic concurrency token for the system settings record.</summary>
    public byte[]? RowVersion { get; init; }
}

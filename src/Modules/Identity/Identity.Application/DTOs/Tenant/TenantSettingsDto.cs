namespace Identity.Application.DTOs.Tenant;

using Identity.Domain.Enums;

/// <summary>
/// Tenant settings response DTO
/// </summary>
public record TenantSettingsResponse
{
    /// <summary>Durable Site/Facility/Resource authorization policy for Venue operations.</summary>
    public VenueOperatorScopeMode VenueOperatorScopeMode { get; init; } =
        VenueOperatorScopeMode.TenantWide;

    // Quota settings
    public int MaxAdmins { get; init; } = -1;
    public int MaxRoles { get; init; } = -1;
    public int MaxSubTenants { get; init; } = -1;

    // Security settings
    public int PasswordMinLength { get; init; } = 8;
    public bool PasswordRequireUppercase { get; init; } = true;
    public bool PasswordRequireNumber { get; init; } = true;
    public bool PasswordRequireSpecial { get; init; } = false;
    public int? PasswordExpiryDays { get; init; }
    public int LoginLockoutThreshold { get; init; } = 5;
    public int LoginLockoutMinutes { get; init; } = 15;
    public bool Require2FA { get; init; } = false;

    // Audit settings
    public int AuditRetentionDays { get; init; } = 90;
    public bool AuditEnabled { get; init; } = true;

    // Branding settings
    public string? LogoUrl { get; init; }
    public string? PrimaryColor { get; init; }
    public string? CompanyName { get; init; }
    public string? SecondaryColor { get; init; }
    public string? FaviconUrl { get; init; }
    public string? LoginHeadline { get; init; }
    public string? LoginSubtitle { get; init; }

    // Identity Provider settings
    public string IdentityProviderMode { get; init; } = "inherit";

    // Customization system
    public string? LoginBrandingJson { get; init; }
    public string? DashboardThemeJson { get; init; }
    public string? AllowedLayoutsJson { get; init; }
    public bool AllowAdminThemeOverride { get; init; }
    public string? AllowedAdminSettingsJson { get; init; }
    public string? DraftBrandingJson { get; init; }
    public string? DraftDashboardThemeJson { get; init; }
    public string? LoginTextOverridesJson { get; init; }
    public string? CustomFeaturesJson { get; init; }
    public string? SlotConfigJson { get; init; }
    public string? AuthPagesBrandingJson { get; init; }
    public string? DraftAuthPagesBrandingJson { get; init; }
    public string? TermsOfServiceUrl { get; init; }
    public string? PrivacyPolicyUrl { get; init; }
    public int SettingsVersion { get; init; }
    public bool IsSafeMode { get; init; }

    /// <summary>
    /// Context mode: "my" (tenant admin), "system" (system admin), "tenant" (drilldown)
    /// </summary>
    public string Mode { get; init; } = "my";
}

/// <summary>
/// Request to update tenant settings
/// </summary>
public record UpdateTenantSettingsRequest
{
    public byte[]? RowVersion { get; set; }

    /// <summary>Null leaves the Venue operational scope policy unchanged.</summary>
    public VenueOperatorScopeMode? VenueOperatorScopeMode { get; init; }

    // Quota settings (null = don't change)
    public int? MaxAdmins { get; init; }
    public int? MaxRoles { get; init; }
    public int? MaxSubTenants { get; init; }

    // Security settings (null = don't change)
    public int? PasswordMinLength { get; init; }
    public bool? PasswordRequireUppercase { get; init; }
    public bool? PasswordRequireNumber { get; init; }
    public bool? PasswordRequireSpecial { get; init; }
    public int? PasswordExpiryDays { get; init; }
    public int? LoginLockoutThreshold { get; init; }
    public int? LoginLockoutMinutes { get; init; }
    public bool? Require2FA { get; init; }

    // Audit settings (null = don't change)
    public int? AuditRetentionDays { get; init; }
    public bool? AuditEnabled { get; init; }

    // Branding settings (null = don't change)
    public string? LogoUrl { get; init; }
    public string? PrimaryColor { get; init; }
    public string? CompanyName { get; init; }
    public string? SecondaryColor { get; init; }
    public string? FaviconUrl { get; init; }
    public string? LoginHeadline { get; init; }
    public string? LoginSubtitle { get; init; }

    // Identity Provider settings (null = don't change)
    public string? IdentityProviderMode { get; init; }

    // Customization settings (null = don't change)
    public string? LoginBrandingJson { get; init; }
    public string? DashboardThemeJson { get; init; }
    public string? AllowedLayoutsJson { get; init; }
    public bool? AllowAdminThemeOverride { get; init; }
    public string? AllowedAdminSettingsJson { get; init; }
    public string? DraftBrandingJson { get; init; }
    public string? DraftDashboardThemeJson { get; init; }
    public string? LoginTextOverridesJson { get; init; }
    public string? CustomFeaturesJson { get; init; }
    public string? SlotConfigJson { get; init; }
    public string? AuthPagesBrandingJson { get; init; }
    public string? DraftAuthPagesBrandingJson { get; init; }
    public string? TermsOfServiceUrl { get; init; }
    public string? PrivacyPolicyUrl { get; init; }
}

/// <summary>Request to reset draft branding to a known baseline.</summary>
/// <summary>
/// Represents the ResetBrandingRequest type.
/// </summary>
public record ResetBrandingRequest
{
    /// <summary>Published, GlobalDefault, or FactoryDefault</summary>
    public string Type { get; init; } = "Published";
}

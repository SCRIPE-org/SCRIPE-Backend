namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Public DTO returned by the pre-authentication domain resolution endpoint.
/// Contains only safe-to-expose branding data — no internal IDs, no secrets.
/// Enhanced with customization system fields for login page rendering.
/// </summary>
public record PublicTenantBrandingDto(
    string? TenantId,
    string Name,
    string? CompanyName,
    string? LogoUrl,
    string? FaviconUrl,
    string? PrimaryColor,
    string? SecondaryColor,
    string? LoginHeadline,
    string? LoginSubtitle,
    string IdentityProviderMode,
    // Customization system
    string? LoginBrandingJson = null,
    string? LoginTextOverridesJson = null,
    string? CustomFeaturesJson = null,
    string? SlotConfigJson = null,
    string? DashboardThemeJson = null,    // tenant display defaults (theme, language, sidebar)
                                          // Admin override control — determines which dashboard settings individual admins can customize
    bool AllowAdminThemeOverride = true,
    string? AllowedAdminSettingsJson = null,
    string? AuthPagesBrandingJson = null,  // per-auth-page overrides (register, forgot-password, etc.)
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null,
    bool IsSafeMode = false,
    string? Status = null,          // "suspended" | "canceled" | null (active)
    string? StatusReason = null,    // suspension/cancellation reason
                                    // Versioning
    string? DraftBrandingJson = null,
    int SettingsVersion = 0,
    /// <summary>
    /// Context mode: "my" (tenant admin), "system" (system admin), "tenant" (drilldown)
    /// </summary>
    string Mode = "my"
);

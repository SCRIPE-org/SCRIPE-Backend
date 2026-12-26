using Identity.Application.Abstractions;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Public DTO returned by the pre-authentication domain resolution endpoint.
/// Contains only safe-to-expose branding data — no internal IDs, no secrets.
/// Enhanced with customization system fields for login page rendering.
/// </summary>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform administrators.</param>
/// <param name="Name">Display name of the tenant.</param>
/// <param name="CompanyName">Configured company display name.</param>
/// <param name="LogoUrl">Brand logo image URL.</param>
/// <param name="FaviconUrl">Browser favicon URL.</param>
/// <param name="PrimaryColor">Primary brand accent color.</param>
/// <param name="SecondaryColor">Secondary brand accent color.</param>
/// <param name="LoginHeadline">Custom headline rendered on the login page.</param>
/// <param name="LoginSubtitle">Custom subtitle rendered on the login page.</param>
/// <param name="IdentityProviderMode">External identity provider inheritance mode.</param>
/// <param name="LoginBrandingJson">Serialized login page visual branding JSON.</param>
/// <param name="LoginTextOverridesJson">Serialized login screen localized copy overrides JSON.</param>
/// <param name="CustomFeaturesJson">Serialized custom showcase feature blocks JSON.</param>
/// <param name="SlotConfigJson">Serialized login page layout slot configuration JSON.</param>
/// <param name="DashboardThemeJson">Tenant display defaults (theme, language, sidebar).</param>
/// <param name="AllowAdminThemeOverride">True if individual admins may override dashboard theme settings.</param>
/// <param name="AllowedAdminSettingsJson">JSON allow-list of dashboard settings admins can customize.</param>
/// <param name="AuthPagesBrandingJson">Per-auth-page overrides (register, forgot-password, etc.).</param>
/// <param name="TermsOfServiceUrl">Terms of Service link URL.</param>
/// <param name="PrivacyPolicyUrl">Privacy Policy link URL.</param>
/// <param name="IsSafeMode">True when custom branding overrides are temporarily disabled via safe mode.</param>
/// <param name="Status">Tenant status: "suspended", "canceled", or null when active.</param>
/// <param name="StatusReason">Administrative suspension or cancellation reason, if applicable.</param>
/// <param name="DraftBrandingJson">Serialized unpublished draft branding JSON.</param>
/// <param name="SettingsVersion">Monotonic version number of the tenant settings snapshot.</param>
/// <param name="Mode">Context mode: "my" (tenant admin), "system" (system admin), "tenant" (drilldown)</param>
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
    string? DashboardThemeJson = null, // tenant display defaults (theme, language, sidebar)
    // Admin override control — determines which dashboard settings individual admins can customize
    bool AllowAdminThemeOverride = true,
    string? AllowedAdminSettingsJson = null,
    string? AuthPagesBrandingJson = null, // per-auth-page overrides (register, forgot-password, etc.)
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null,
    bool IsSafeMode = false,
    string? Status = null, // "suspended" | "canceled" | null (active)
    string? StatusReason = null, // suspension/cancellation reason
    // Versioning
    string? DraftBrandingJson = null,
    int SettingsVersion = 0,
    string Mode = "my",
    PasswordPolicyDto? PasswordPolicy = null,
    Identity.Domain.Enums.TenantAuthenticationMode AuthenticationMode =
        Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
    bool AllowOwnerBreakGlassLocalLogin = true,
    string? DisplayName = null,
    string? DarkLogoUrl = null,
    string? VerifiedDomain = null,
    string GovernedThemeMode = "system",
    string? DefaultThemeMode = null,
    string? DefaultLanguage = null,
    bool DefaultSidebarCollapsed = false,
    bool AllowUserPreferenceOverride = true,
    string? AllowedUserPreferencePathsJson = null
);

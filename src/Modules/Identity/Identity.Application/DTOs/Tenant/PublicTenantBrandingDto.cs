namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Public DTO returned by the pre-authentication domain resolution endpoint.
/// Contains only safe-to-expose branding data — no internal IDs, no secrets.
/// </summary>
public record PublicTenantBrandingDto(
    string TenantId,
    string Name,
    string? CompanyName,
    string? LogoUrl,
    string? FaviconUrl,
    string? PrimaryColor,
    string? SecondaryColor,
    string? LoginHeadline,
    string? LoginSubtitle,
    string IdentityProviderMode,
    string? Status = null,          // "suspended" | "canceled" | null (active)
    string? StatusReason = null     // suspension/cancellation reason
);

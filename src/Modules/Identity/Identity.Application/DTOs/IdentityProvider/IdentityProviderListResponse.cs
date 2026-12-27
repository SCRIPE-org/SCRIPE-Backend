namespace Identity.Application.DTOs.IdentityProvider;

/// <summary>
/// Response DTO for identity provider list items (GET list)
/// </summary>
public sealed record IdentityProviderListResponse(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    bool EnabledForOperationalUsers,
    bool EnabledForCustomerAccounts,
    bool IsActive,
    int DisplayOrder,
    string? IconUrl,
    string? ButtonColor,
    DateTime CreatedAt,
    bool TrustIdpMfa = false
);

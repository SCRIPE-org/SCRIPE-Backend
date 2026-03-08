namespace Identity.Application.DTOs.OAuthApplication;

/// <summary>
/// Response DTO for OAuth application list items (GET list)
/// Matches frontend OAuthAppListItemJson contract.
/// </summary>
public sealed record OAuthApplicationListResponse(
    string Id,
    string DisplayName,
    string Protocol,
    string ClientId,
    string ClientType,
    string AllowedScopes,
    string AllowedGrantTypes,
    bool IsActive,
    bool RequirePkce,
    string? LogoUri,
    string? Description,
    DateTime CreatedAt
);

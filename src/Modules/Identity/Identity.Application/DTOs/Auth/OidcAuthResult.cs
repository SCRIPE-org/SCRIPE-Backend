namespace Identity.Application.Commands.Auth;

/// <summary>
/// Authentication result returned by OIDC callback and workspace-selection handlers.
/// </summary>
public sealed record OidcAuthResult(
    bool RequiresWorkspaceSelection,
    bool NoLinkedAccount = false,
    IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces = null,
    string? Token = null,
    string? Type = null, // "admin" or "user"
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? ExpiresAt = null,
    string? ProviderName = null,
    string? Email = null,
    string? Name = null,
    string? ProviderKey = null,
    string? IdentityProviderId = null,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null
);

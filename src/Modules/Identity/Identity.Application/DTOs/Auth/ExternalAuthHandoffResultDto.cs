using Identity.Application.Commands.Auth;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Canonical response payload returned by <c>POST /api/v1/auth/sso/handoff</c>
/// when redeeming a single-use <c>ExternalAuthHandoffTicket</c>.
/// </summary>
public sealed record ExternalAuthHandoffResultDto(
    string Purpose,
    string? Protocol = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantId = null,
    string? TargetTenantCode = null,
    string? Type = null,
    bool Linked = false,
    bool RequiresWorkspaceSelection = false,
    IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces = null,
    string? Token = null,
    string? ProviderName = null,
    string? Email = null,
    string? ProviderKey = null,
    string? IdentityProviderId = null,
    bool Requires2FA = false,
    string? TwoFactorPendingToken = null,
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? ExpiresAt = null,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null,
    bool MustChangePassword = false,
    bool RequireMfaEnrollment = false,
    bool StaySignedIn = false
);

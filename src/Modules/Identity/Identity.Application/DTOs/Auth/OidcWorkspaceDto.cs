namespace Identity.Application.Commands.Auth;

/// <summary>
/// Workspace option returned during OIDC authentication when multiple operator workspaces match.
/// </summary>
public sealed record OidcWorkspaceDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string? LogoUrl,
    bool IsPlatformUser,
    bool IsActivated,
    bool IsDisabled,
    bool IsPasswordVerified
);

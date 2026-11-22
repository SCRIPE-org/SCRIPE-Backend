namespace Identity.Application.Commands.Auth;

/// <summary>
/// Workspace option returned during OIDC authentication when multiple administrator workspaces match.
/// </summary>
public sealed record OidcWorkspaceDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string? LogoUrl,
    bool IsPlatformAdmin,
    bool IsActivated,
    bool IsDisabled,
    bool IsPasswordVerified
);

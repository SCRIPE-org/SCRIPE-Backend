namespace Identity.Application.Queries.Auth;

/// <summary>Summary of a single workspace (tenant) the user has user access to.</summary>
public sealed record WorkspaceInfo(
    string TenantCode, // Used to build login URL: /login?_tenant={TenantCode}
    string TenantName,
    string? LogoUrl,
    bool IsPlatformUser, // true = this is the platform (system) user account
    bool IsActivated // false = setup email pending
);

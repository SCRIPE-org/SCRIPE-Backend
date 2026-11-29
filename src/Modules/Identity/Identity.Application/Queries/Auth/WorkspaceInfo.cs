namespace Identity.Application.Queries.Auth;

/// <summary>Summary of a single workspace (tenant) the user has admin access to.</summary>
public sealed record WorkspaceInfo(
    string TenantCode, // Used to build login URL: /login?_tenant={TenantCode}
    string TenantName,
    string? LogoUrl,
    bool IsPlatformAdmin, // true = this is the platform (system) admin account
    bool IsActivated // false = setup email pending
);

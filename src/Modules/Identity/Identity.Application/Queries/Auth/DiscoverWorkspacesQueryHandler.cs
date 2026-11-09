using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
//  Workspace Discovery — Query + Response
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Given an email address, discover all tenants this admin belongs to.
/// Used by the workspace picker on the login page for multi-tenant users.
/// </summary>
public sealed record DiscoverWorkspacesQuery(string Email)
    : IQuery<Result<DiscoverWorkspacesResponse>>;

/// <summary>Result of workspace discovery for a given email.</summary>
/// <summary>
/// Represents the DiscoverWorkspacesResponse type.
/// </summary>
public sealed record DiscoverWorkspacesResponse(
    IReadOnlyList<WorkspaceInfo> Workspaces,
    bool HasPlatformAccess
);

/// <summary>Summary of a single workspace (tenant) the user has admin access to.</summary>
/// <summary>
/// Represents the WorkspaceInfo type.
/// </summary>
public sealed record WorkspaceInfo(
    string TenantCode, // Used to build login URL: /login?_tenant={TenantCode}
    string TenantName,
    string? LogoUrl,
    bool IsPlatformAdmin, // true = this is the platform (system) admin account
    bool IsActivated // false = setup email pending
);

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
//  Handler
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Finds all admin workspaces for a given email.
/// This endpoint is public (no auth) to support the pre-login discovery flow.
/// Does NOT return passwords or sensitive data — only display information.
/// </summary>
public sealed class DiscoverWorkspacesQueryHandler
    : IRequestHandler<DiscoverWorkspacesQuery, Result<DiscoverWorkspacesResponse>>
{
    private readonly IAdminRepository _adminRepository;

    public DiscoverWorkspacesQueryHandler(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    public async Task<Result<DiscoverWorkspacesResponse>> Handle(
        DiscoverWorkspacesQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return new DiscoverWorkspacesResponse([], false);

        var email = request.Email.Trim().ToLowerInvariant();
        var admins = await _adminRepository.FindByEmailAcrossTenantsAsync(email, ct);

        if (admins.Count == 0)
        {
            // Return empty result — do NOT reveal whether email exists (prevent enumeration)
            return new DiscoverWorkspacesResponse([], false);
        }

        var workspaces = new List<WorkspaceInfo>();
        var hasPlatformAccess = false;

        foreach (var admin in admins)
        {
            // Platform admin (system) — no TenantId, is super admin
            if (admin.TenantId == null && admin.IsSuperAdmin)
            {
                hasPlatformAccess = true;
                workspaces.Add(
                    new WorkspaceInfo(
                        TenantCode: "__platform__",
                        TenantName: "Platform",
                        LogoUrl: null,
                        IsPlatformAdmin: true,
                        IsActivated: admin.IsAccountActivated
                    )
                );
                continue;
            }

            // Tenant admin
            if (admin.Tenant != null)
            {
                workspaces.Add(
                    new WorkspaceInfo(
                        TenantCode: admin.Tenant.Code,
                        TenantName: admin.Tenant.Name,
                        LogoUrl: null, // Could add logo URL from TenantSettings if needed
                        IsPlatformAdmin: false,
                        IsActivated: admin.IsAccountActivated
                    )
                );
            }
        }

        return new DiscoverWorkspacesResponse(workspaces, hasPlatformAccess);
    }
}

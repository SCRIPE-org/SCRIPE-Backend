using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Finds all admin workspaces for a given email.
/// This endpoint is public (no auth) to support the pre-login discovery flow.
/// Does NOT return passwords or sensitive data — only display information.
/// </summary>
public sealed class DiscoverWorkspacesQueryHandler
    : IRequestHandler<DiscoverWorkspacesQuery, Result<DiscoverWorkspacesResponse>>
{
    private readonly IAdminRepository _adminRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="DiscoverWorkspacesQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    public DiscoverWorkspacesQueryHandler(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    /// <summary>
    /// Handles <see cref="DiscoverWorkspacesQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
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

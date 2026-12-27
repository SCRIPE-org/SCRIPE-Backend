using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Finds all user workspaces for a given email.
/// This endpoint is public (no auth) to support the pre-login discovery flow.
/// Does NOT return passwords or sensitive data — only display information.
/// </summary>
public sealed class DiscoverWorkspacesQueryHandler
    : IRequestHandler<DiscoverWorkspacesQuery, Result<DiscoverWorkspacesResponse>>
{
    private readonly IUserRepository _userRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="DiscoverWorkspacesQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator accounts and workspace memberships.</param>
    public DiscoverWorkspacesQueryHandler(IUserRepository userRepository)
    {
        _userRepository = userRepository;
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
        var users = await _userRepository.FindByEmailAcrossTenantsAsync(email, ct);

        if (users.Count == 0)
        {
            // Return empty result — do NOT reveal whether email exists (prevent enumeration)
            return new DiscoverWorkspacesResponse([], false);
        }

        var workspaces = new List<WorkspaceInfo>();
        var hasPlatformAccess = false;

        foreach (var user in users)
        {
            // Platform user (system) — no TenantId, is super user
            if (user.TenantId == null && user.IsSuperUser)
            {
                hasPlatformAccess = true;
                workspaces.Add(
                    new WorkspaceInfo(
                        TenantCode: "__platform__",
                        TenantName: "Platform",
                        LogoUrl: null,
                        IsPlatformUser: true,
                        IsActivated: user.IsAccountActivated
                    )
                );
                continue;
            }

            // Tenant user
            if (user.Tenant != null)
            {
                workspaces.Add(
                    new WorkspaceInfo(
                        TenantCode: user.Tenant.Code,
                        TenantName: user.Tenant.Name,
                        LogoUrl: null, // Could add logo URL from TenantSettings if needed
                        IsPlatformUser: false,
                        IsActivated: user.IsAccountActivated
                    )
                );
            }
        }

        return new DiscoverWorkspacesResponse(workspaces, hasPlatformAccess);
    }
}

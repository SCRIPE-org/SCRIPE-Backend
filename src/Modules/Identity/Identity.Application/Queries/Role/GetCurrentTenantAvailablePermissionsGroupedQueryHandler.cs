using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Application.Queries.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetCurrentTenantAvailablePermissionsGroupedQuery.
/// Returns permissions grouped by Module → Category:
/// - Super admin (TenantId == null): ALL permissions in catalog
/// - Tenant admin: only the tenant's assigned permission pool
/// Used by the Role Detail page. Eliminates all client-side grouping.
/// </summary>
public sealed class GetCurrentTenantAvailablePermissionsGroupedQueryHandler
    : IRequestHandler<
        GetCurrentTenantAvailablePermissionsGroupedQuery,
        Result<List<PermissionModuleGroup>>
    >
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantAvailablePermissionsGroupedQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCurrentTenantAvailablePermissionsGroupedQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantAvailablePermissionsGroupedQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionModuleGroup>>> Handle(
        GetCurrentTenantAvailablePermissionsGroupedQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        IEnumerable<Identity.Domain.Entities.Permission> permissions;

        if (tenantId == null)
        {
            // Super admin: full catalog MINUS tenant-scoped product modules.
            // Permissions with RequiredFeature starting with "Modules." belong to
            // product modules (CRM, HRMS, Accounting, etc.) that require tenant
            // context. These should only appear in edition feature assignment and
            // tenant-level permission dialogs — not in platform admin roles.
            permissions = allPermissions.Where(p =>
                string.IsNullOrEmpty(p.RequiredFeature)
                || !p.RequiredFeature.StartsWith("Modules.", StringComparison.OrdinalIgnoreCase)
            );
        }
        else
        {
            // Tenant admin: scoped to tenant's permission pool
            var permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                tenantId.Value,
                ct
            );
            var permissionIdSet = permissionIds.ToHashSet();
            permissions = allPermissions.Where(p => permissionIdSet.Contains(p.Id));
        }

        // Apply optional search filter
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            permissions = permissions.Where(p =>
                (p.Resource?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.Action?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.NameEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.DescriptionEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
            );
        }

        // Delegate to shared grouping utility
        return GetGroupedPermissionsQueryHandler.BuildModuleGroups(permissions, _mapper);
    }
}

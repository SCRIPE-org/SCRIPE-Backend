using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetCurrentTenantAvailablePermissionsQuery - get permissions available for role assignment
/// - If TenantId == null (super admin): returns ALL permissions
/// - Else: returns current tenant's permission pool
/// </summary>
public sealed class GetCurrentTenantAvailablePermissionsQueryHandler
    : IRequestHandler<GetCurrentTenantAvailablePermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantAvailablePermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCurrentTenantAvailablePermissionsQueryHandler(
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
    /// Handles <see cref="GetCurrentTenantAvailablePermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetCurrentTenantAvailablePermissionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        List<Identity.Domain.Entities.Permission> permissions;

        if (tenantId == null)
        {
            // Super admin: return ALL permissions
            var allPermissions = await _permissionRepository.GetAllAsync(ct);
            permissions = allPermissions.ToList();
        }
        else
        {
            // Tenant user: return only tenant's available permissions
            var permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                tenantId.Value,
                ct
            );
            var permissionIdSet = permissionIds.ToHashSet();

            var allPermissions = await _permissionRepository.GetAllAsync(ct);
            permissions = allPermissions.Where(p => permissionIdSet.Contains(p.Id)).ToList();
        }

        // Apply category filter if provided
        if (!string.IsNullOrEmpty(request.Category))
        {
            permissions = permissions
                .Where(p =>
                    p.Category != null
                    && p.Category.Equals(request.Category, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();
        }

        // Map to response
        var result = permissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ToList();

        return result;
    }
}

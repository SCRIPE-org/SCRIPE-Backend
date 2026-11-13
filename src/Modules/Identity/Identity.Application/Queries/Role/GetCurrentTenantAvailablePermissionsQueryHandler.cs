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

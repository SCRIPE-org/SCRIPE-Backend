using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantPermissionsQuery - get permissions available to a specific tenant
/// Used by RolePermissionsDialog when assigning permissions to roles
/// </summary>
public sealed class GetTenantPermissionsQueryHandler
    : IRequestHandler<GetTenantPermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetTenantPermissionsQueryHandler(
        ITenantRepository tenantRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetTenantPermissionsQuery request,
        CancellationToken ct
    )
    {
        // Resolve tenant ID — supports both encrypted IDs and raw GUIDs
        var decrypted = _idEncryption.TryDecrypt(request.TenantId);
        Guid tenantId;
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            tenantId = decrypted.Value;
        }
        else if (Guid.TryParse(request.TenantId, out var rawGuid))
        {
            tenantId = rawGuid;
        }
        else
        {
            return Error.Validation(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        }

        if (!_currentUser.HasPermission("tenants.view")
            || !_currentUser.CanAccessTenant(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Check data scope access
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get permissions assigned to this tenant
        var permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
            tenantId,
            ct
        );
        var permissionIdSet = permissionIds.ToHashSet();

        // Get all permissions and filter to this tenant's
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        var tenantPermissions = allPermissions.Where(p => permissionIdSet.Contains(p.Id)).ToList();

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            tenantPermissions = tenantPermissions
                .Where(p =>
                    p.PermissionCode.ToLower().Contains(search)
                    || p.Resource.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(search))
                    || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(search))
                )
                .ToList();
        }

        // Map to response
        var result = tenantPermissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetAvailablePermissionsForTenantCreationQuery
/// Returns permissions that can be assigned when creating a child tenant
/// </summary>
public sealed class GetAvailablePermissionsForTenantCreationQueryHandler
    : IRequestHandler<
        GetAvailablePermissionsForTenantCreationQuery,
        Result<List<PermissionResponse>>
    >
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetAvailablePermissionsForTenantCreationQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetAvailablePermissionsForTenantCreationQuery request,
        CancellationToken cancellationToken
    )
    {
        // Get all permissions
        var allPermissions = await _permissionRepository.GetAllAsync(cancellationToken);

        List<Identity.Domain.Entities.Permission> availablePermissions;

        // Determine available permissions based on context
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            // Creating child of specific parent - use parent's permissions
            var parentIdDecrypted = _idEncryption.TryDecrypt(request.ParentTenantId);
            if (parentIdDecrypted is null)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }
            var parentId = parentIdDecrypted.Value;
            var parent = await _tenantRepository.GetByIdAsync(parentId, cancellationToken);
            if (parent == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            if (!_currentUser.CanAccessTenant(parentId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            // Get parent's available permission IDs
            var parentPermissionIds =
                await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                    parentId,
                    cancellationToken
                );
            var parentPermissionSet = parentPermissionIds.ToHashSet();

            availablePermissions = allPermissions
                .Where(p => parentPermissionSet.Contains(p.Id))
                .ToList();
        }
        else if (_currentUser.ClaimTenantId.HasValue)
        {
            // Tenant admin creating root child - use their HOME tenant's permissions
            // (ClaimTenantId, not TenantId which could be drilled-down context)
            var currentTenantPermissionIds =
                await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                    _currentUser.ClaimTenantId.Value,
                    cancellationToken
                );
            var tenantPermissionSet = currentTenantPermissionIds.ToHashSet();

            availablePermissions = allPermissions
                .Where(p => tenantPermissionSet.Contains(p.Id))
                .ToList();
        }
        else
        {
            // System admin creating root tenant - all permissions available
            availablePermissions = allPermissions.ToList();
        }

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            availablePermissions = availablePermissions
                .Where(p =>
                    p.PermissionCode.ToLower().Contains(search)
                    || p.Resource.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(search))
                    || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(search))
                )
                .ToList();
        }

        // Map to response with encrypted IDs
        var result = availablePermissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}

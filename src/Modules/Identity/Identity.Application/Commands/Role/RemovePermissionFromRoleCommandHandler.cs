using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for RemovePermissionFromRoleCommand
/// </summary>
public sealed class RemovePermissionFromRoleCommandHandler
    : IRequestHandler<RemovePermissionFromRoleCommand, Result>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantGuardianService? _guardianService;
    private readonly IAdminRepository? _adminRepository;
    private readonly IRoleAuditService? _roleAuditService;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemovePermissionFromRoleCommandHandler"/> class.
    /// </summary>
    public RemovePermissionFromRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ITenantGuardianService? guardianService = null,
        IAdminRepository? adminRepository = null,
        IRoleAuditService? roleAuditService = null,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _permissionCache = permissionCache;
        _l = localizer;
        _currentUser = currentUser;
        _guardianService = guardianService;
        _adminRepository = adminRepository;
        _roleAuditService = roleAuditService;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Handles the remove permission from role operation.
    /// </summary>
    public async Task<Result> Handle(RemovePermissionFromRoleCommand request, CancellationToken ct)
    {
        var roleIdDecrypted = ResolveGuid(request.RoleId);
        var permissionIdDecrypted = ResolveGuid(request.PermissionId);

        if (
            roleIdDecrypted is null
            || roleIdDecrypted == Guid.Empty
            || permissionIdDecrypted is null
            || permissionIdDecrypted == Guid.Empty
        )
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }
        var roleId = roleIdDecrypted.Value;
        var permissionId = permissionIdDecrypted.Value;

        var role = await _roleRepository.GetWithPermissionsAsync(roleId, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        if (!_currentUser.HasPermissionForTenant("roles.manage_permissions", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.manage_permissions",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!role.TenantId.HasValue)
            {
                // Can only remove permission from global roles if I am super admin
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }
        }

        if (role.IsSystem || role.IsPermissionLocked)
        {
            return Error.Validation(ErrorCodes.RoleSystemProtected, _l["role.cannotModifySystem"]);
        }

        if (_guardianService != null)
        {
            var guardianResult = await _guardianService.ValidateRolePermissionChange(roleId, ct);
            if (guardianResult.IsFailure)
            {
                return guardianResult;
            }
        }

        if (!AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser))
        {
            var callerBestPriority = await RolePriorityPolicyHelper.ResolveCallerMinPriorityAsync(
                _currentUser,
                _adminRepository,
                _roleRepository,
                ct
            );
            if (callerBestPriority.HasValue && role.Priority <= callerBestPriority.Value)
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.RoleInsufficientPriority,
                    "role.insufficientPriority"
                );
            }
        }

        var rolePermission = role.RolePermissions.FirstOrDefault(rp =>
            rp.PermissionId == permissionId
        );
        if (rolePermission == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
        }

        role.RolePermissions.Remove(rolePermission);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_roleAuditService is not null)
        {
            await _roleAuditService.LogPermissionsChangeAsync(
                new RolePermissionsAuditEvent(
                    RoleId: roleId,
                    AddedPermissionIds: Array.Empty<Guid>(),
                    RemovedPermissionIds: [permissionId],
                    ModifiedBy: _currentUser.Id,
                    OccurredAt: DateTime.UtcNow
                ),
                ct
            );
        }

        // Invalidate cache for all admins with this role
        _permissionCache.InvalidateByRole(roleId);

        await WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
            _navCacheStampService,
            role.TenantId,
            ct
        );

        if (_cacheService is not null)
        {
            var rolesPrefix = Core.Application.Caching.TenantCacheScope.BuildScopedPrefix(
                role.TenantId,
                "Roles:"
            );
            var permissionsPrefix = Core.Application.Caching.TenantCacheScope.BuildScopedPrefix(
                role.TenantId,
                "Permissions:"
            );
            await _cacheService.RemoveByPrefixAsync(rolesPrefix, ct);
            await _cacheService.RemoveByPrefixAsync(permissionsPrefix, ct);
            if (role.TenantId.HasValue)
            {
                await _cacheService.RemoveByPrefixAsync("Roles:", ct);
                await _cacheService.RemoveByPrefixAsync("Permissions:", ct);
            }
        }

        return Result.Success();
    }

    private Guid? ResolveGuid(string rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId))
            return null;

        var decrypted = _idEncryption.TryDecrypt(rawId);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
            return decrypted;

        return Guid.TryParse(rawId, out var parsed) && parsed != Guid.Empty ? parsed : null;
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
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
        IAdminRepository? adminRepository = null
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
    }

    /// <summary>
    /// Handles the remove permission from role operation.
    /// </summary>
    public async Task<Result> Handle(RemovePermissionFromRoleCommand request, CancellationToken ct)
    {
        var roleIdDecrypted = _idEncryption.TryDecrypt(request.RoleId);
        var permissionIdDecrypted = _idEncryption.TryDecrypt(request.PermissionId);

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

        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _adminRepository != null
            && _currentUser.Id.HasValue
        )
        {
            var now = DateTime.UtcNow;
            var caller = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (caller != null)
            {
                var callerBestPriority = caller
                    .AdminRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && ar.Role != null
                        && !ar.Role.IsDeleted
                    )
                    .Select(ar => ar.Role!.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();
                if (role.Priority <= callerBestPriority)
                {
                    return AccountScopePolicyHelper.Forbidden(
                        _l,
                        ErrorCodes.RoleInsufficientPriority,
                        "role.insufficientPriority"
                    );
                }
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

        // Invalidate cache for all admins with this role
        _permissionCache.InvalidateByRole(roleId);

        return Result.Success();
    }
}

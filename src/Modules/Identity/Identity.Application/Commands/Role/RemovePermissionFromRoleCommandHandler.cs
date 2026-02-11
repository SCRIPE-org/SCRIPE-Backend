using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for RemovePermissionFromRoleCommand
/// </summary>
public sealed class RemovePermissionFromRoleCommandHandler
    : ICommandHandler<RemovePermissionFromRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminPermissionCache _permissionCache;

    public RemovePermissionFromRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAdminPermissionCache permissionCache
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _permissionCache = permissionCache;
    }

    public async Task<Result> Handle(RemovePermissionFromRoleCommand request, CancellationToken ct)
    {
        var roleId = _idEncryption.Decrypt(request.RoleId);
        var permissionId = _idEncryption.Decrypt(request.PermissionId);

        if (roleId == Guid.Empty || permissionId == Guid.Empty)
        {
            return Error.NotFound("Invalid role or permission ID");
        }

        var role = await _roleRepository.GetWithPermissionsAsync(roleId, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.update", ct);
        if (accessibleTenantIds != null)
        {
             if (!role.TenantId.HasValue)
            {
                // Can only remove permission from global roles if I am super admin
                return Error.NotFound("Role not found");
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound("Role not found");
            }
        }

        var rolePermission = role.RolePermissions.FirstOrDefault(rp =>
            rp.PermissionId == permissionId
        );
        if (rolePermission == null)
        {
            return Error.NotFound("Permission not assigned to this role");
        }

        role.RolePermissions.Remove(rolePermission);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate cache for all admins with this role
        _permissionCache.InvalidateByRole(roleId);

        return Result.Success();
    }
}

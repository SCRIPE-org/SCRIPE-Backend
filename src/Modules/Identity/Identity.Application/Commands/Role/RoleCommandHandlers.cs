using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for UpdateRoleCommand
/// </summary>
public sealed class UpdateRoleCommandHandler : ICommandHandler<UpdateRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public UpdateRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateRoleCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid role ID");
        }

        var role = await _roleRepository.GetByIdAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        if (role.IsSystem)
        {
            return Error.Validation("Cannot modify system roles");
        }

        // Priority validation: user cannot set higher priority (lower number) than their own
        if (_currentUser.Id.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (admin != null && admin.AdminRoles.Any())
            {
                var userMinPriority = admin.AdminRoles
                    .Where(ar => ar.Role != null)
                    .Select(ar => ar.Role!.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();
                
                if (request.Priority < userMinPriority)
                {
                    return Error.Validation($"Cannot set role priority to {request.Priority}. Your minimum priority is {userMinPriority}.");
                }
            }
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.update", ct);
        if (accessibleTenantIds != null)
        {
            // If role is global (TenantId is null), typically only super admins (accessibleTenantIds == null) can edit.
            // Or if I have access to "all", but accessibleTenantIds != null means I am restricted.
            if (!role.TenantId.HasValue)
            {
                // I am restricted, but role is global. Can I edit global roles?
                // Usually NO, unless I am Super Admin.
                return Error.NotFound("Role not found");
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound("Role not found");
            }
        }

        role.Name = request.Name;
        role.Description = request.Description;
        role.Priority = request.Priority;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for DeleteRoleCommand
/// Supports admin transfer to fallback role before deletion
/// </summary>
public sealed class DeleteRoleCommandHandler : ICommandHandler<DeleteRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public DeleteRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid role ID");
        }

        var role = await _roleRepository.GetByIdAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        if (role.IsSystem)
        {
            return Error.Validation("Cannot delete system roles");
        }

        if (!role.IsDeletable)
        {
            return Error.Validation("This role cannot be deleted");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.delete", ct);
        if (accessibleTenantIds != null)
        {
            if (!role.TenantId.HasValue)
            {
                return Error.NotFound("Role not found");
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound("Role not found");
            }
        }

        // Check if role has admins
        var adminCount = await _roleRepository.CountAdminsWithRoleAsync(id, ct);
        if (adminCount > 0)
        {
            if (string.IsNullOrEmpty(request.FallbackRoleId))
            {
                // Return warning with admin count
                return Error.Validation(
                    $"Cannot delete role with {adminCount} assigned admin(s). Provide a FallbackRoleId to transfer admins before deletion."
                );
            }

            // Validate fallback role
            var fallbackId = _idEncryption.Decrypt(request.FallbackRoleId);
            if (fallbackId == Guid.Empty)
            {
                return Error.NotFound("Invalid fallback role ID");
            }

            var fallbackRole = await _roleRepository.GetByIdAsync(fallbackId, ct);
            if (fallbackRole == null)
            {
                return Error.NotFound("Fallback role not found");
            }

            // Ensure fallback role is in same tenant
            if (role.TenantId != fallbackRole.TenantId)
            {
                return Error.Validation("Fallback role must be in the same tenant");
            }

            // Transfer admins to fallback role via repository
            await _adminRepository.TransferAdminsFromRoleToRoleAsync(id, fallbackId, ct);
        }

        _roleRepository.Delete(role);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for RemovePermissionFromRoleCommand
/// </summary>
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

    public RemovePermissionFromRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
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

        return Result.Success();
    }
}

using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for assign permissions command
/// </summary>
public sealed class AssignPermissionsToRoleCommandHandler : ICommandHandler<AssignPermissionsToRoleCommand, bool>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork,
        IRoleAuditService auditService)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result<bool>> Handle(AssignPermissionsToRoleCommand request, CancellationToken ct)
    {
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
        {
            return Error.NotFound("Role not found");
        }

        var role = await _roleRepository.GetWithPermissionsAsync(roleId.Value, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        // Permission ownership validation: user can only assign permissions they have
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var requestedPermissionIds = new List<Guid>();
        
        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue) continue;

            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null) continue;
            
            // Check if user has this permission - only applies if user is not a super admin
            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden($"Cannot assign permission '{permissionCode}' that you do not have.");
            }
            
            requestedPermissionIds.Add(permissionId.Value);
        }

        // Track old permissions for audit
        var oldPermissionIds = role.RolePermissions.Select(rp => rp.PermissionId).ToList();

        role.RolePermissions.Clear();

        var newPermissionIds = new List<Guid>();
        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue) continue;

            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null) continue;

            newPermissionIds.Add(permissionId.Value);

            var rolePermission = new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = role.Id,
                PermissionId = permissionId.Value,
                ScopeOverride = assignment.ScopeOverride,
                RestrictedFieldsJson = assignment.RestrictedFields != null 
                    ? System.Text.Json.JsonSerializer.Serialize(assignment.RestrictedFields)
                    : null,
                IsActive = true
            };

            role.RolePermissions.Add(rolePermission);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log the permission changes
        var addedPermissions = newPermissionIds.Except(oldPermissionIds).ToList();
        var removedPermissions = oldPermissionIds.Except(newPermissionIds).ToList();
        
        if (addedPermissions.Count > 0 || removedPermissions.Count > 0)
        {
            await _auditService.LogPermissionsChangeAsync(new RolePermissionsAuditEvent(
                RoleId: roleId.Value,
                AddedPermissionIds: addedPermissions,
                RemovedPermissionIds: removedPermissions,
                ModifiedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ), ct);
        }

        return true;
    }
}


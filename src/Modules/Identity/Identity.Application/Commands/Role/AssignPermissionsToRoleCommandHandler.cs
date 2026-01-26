using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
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
    private readonly IUnitOfWork _unitOfWork;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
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

        role.RolePermissions.Clear();

        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue) continue;

            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null) continue;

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

        return true;
    }
}

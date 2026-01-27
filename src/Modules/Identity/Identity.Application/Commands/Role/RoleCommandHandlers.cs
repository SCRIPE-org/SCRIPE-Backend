using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for UpdateRoleCommand
/// </summary>
public sealed class UpdateRoleCommandHandler : ICommandHandler<UpdateRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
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

        role.Name = request.Name;
        role.Description = request.Description;
        role.Priority = request.Priority;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for DeleteRoleCommand
/// </summary>
public sealed class DeleteRoleCommandHandler : ICommandHandler<DeleteRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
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

        _roleRepository.Delete(role);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for RemovePermissionFromRoleCommand
/// </summary>
public sealed class RemovePermissionFromRoleCommandHandler
    : ICommandHandler<RemovePermissionFromRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public RemovePermissionFromRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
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

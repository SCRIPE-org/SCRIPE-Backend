using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Permission;

/// <summary>
/// Handler for UpdatePermissionCommand
/// </summary>
public sealed class UpdatePermissionCommandHandler : ICommandHandler<UpdatePermissionCommand>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public UpdatePermissionCommandHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdatePermissionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid permission ID");
        }

        var permission = await _permissionRepository.GetByIdAsync(id, ct);
        if (permission == null)
        {
            return Error.NotFound("Permission not found");
        }

        // Update fields if provided
        if (request.Description != null)
            permission.Description = request.Description;

        if (request.Category != null)
            permission.Category = request.Category;

        if (request.DefaultScope != null)
            permission.DefaultScope = request.DefaultScope;

        if (request.DisplayOrder.HasValue)
            permission.DisplayOrder = request.DisplayOrder.Value;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for DeletePermissionCommand
/// </summary>
public sealed class DeletePermissionCommandHandler : ICommandHandler<DeletePermissionCommand>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public DeletePermissionCommandHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeletePermissionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid permission ID");
        }

        var permission = await _permissionRepository.GetByIdAsync(id, ct);
        if (permission == null)
        {
            return Error.NotFound("Permission not found");
        }

        _permissionRepository.Delete(permission);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

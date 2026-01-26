using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Permission;

/// <summary>
/// Handler for create permission command
/// </summary>
public sealed class CreatePermissionCommandHandler : ICommandHandler<CreatePermissionCommand, string>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreatePermissionCommandHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreatePermissionCommand request, CancellationToken ct)
    {
        var resource = request.Resource.ToLowerInvariant();
        var action = request.Action.ToLowerInvariant();

        var existing = await _permissionRepository.GetByCodeAsync(resource, action, ct);
        if (existing != null)
        {
            return Error.Conflict($"Permission '{resource}.{action}' already exists");
        }

        var permission = new Identity.Domain.Entities.Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            Description = request.Description,
            Category = request.Category,
            DefaultScope = request.DefaultScope,
            DisplayOrder = request.DisplayOrder,
            IsActive = true,
            IsSystem = false
        };

        await _permissionRepository.AddAsync(permission, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(permission.Id);
    }
}

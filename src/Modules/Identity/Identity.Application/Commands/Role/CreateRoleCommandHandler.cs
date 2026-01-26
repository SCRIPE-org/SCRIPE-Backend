using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for create role command
/// </summary>
public sealed class CreateRoleCommandHandler : ICommandHandler<CreateRoleCommand, string>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateRoleCommandHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var code = request.Code.ToUpperInvariant();

        if (await _roleRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Role with code '{code}' already exists");
        }

        Guid? siteId = null;
        if (!string.IsNullOrEmpty(request.SiteId))
        {
            siteId = _idEncryption.TryDecrypt(request.SiteId);
            if (!siteId.HasValue)
            {
                return Error.Validation("Invalid site ID");
            }
        }

        var role = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = code,
            Description = request.Description,
            SiteId = siteId,
            Priority = request.Priority,
            IsActive = true,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };

        await _roleRepository.AddAsync(role, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(role.Id);
    }
}

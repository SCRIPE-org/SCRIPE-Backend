using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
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
    private readonly IDataScopeService _dataScopeService;

    public CreateRoleCommandHandler(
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

    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var code = request.Code.ToUpperInvariant();

        if (await _roleRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Role with code '{code}' already exists");
        }

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!tenantId.HasValue)
            {
                return Error.Validation("Invalid tenant ID");
            }

            // Validate Data Scope
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.create", ct);
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(tenantId.Value))
                {
                    // Disguise as validation issue or not found
                    return Error.Validation("Invalid tenant ID");
                }
            }
        }
        else
        {
            // Trying to create a GLOBAL role (TenantId = null)
           var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.create", ct);
           if (accessibleTenantIds != null)
           {
               // If I have any restriction, I cannot create global roles
               return Error.Validation("Insufficient permissions to create global roles");
           }
        }

        var role = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = code,
            Description = request.Description,
            TenantId = tenantId,
            Priority = request.Priority,
            IsActive = true,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow,
        };

        await _roleRepository.AddAsync(role, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(role.Id);
    }
}

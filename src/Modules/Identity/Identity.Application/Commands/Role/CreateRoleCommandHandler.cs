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
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public CreateRoleCommandHandler(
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

    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var code = request.Code.ToUpperInvariant();

        if (await _roleRepository.CodeExistsAsync(code, null, ct))
        {
            return Error.Conflict($"Role with code '{code}' already exists");
        }

        // Priority validation: user cannot create roles with higher priority (lower number) than their own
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
                    return Error.Validation($"Cannot create a role with priority {request.Priority}. Your minimum priority is {userMinPriority}.");
                }
            }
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
            Name = request.NameEn, // Primary name for backwards compatibility
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Code = code,
            Description = request.DescriptionEn, // Primary description
            DescriptionEn = request.DescriptionEn,
            DescriptionAr = request.DescriptionAr,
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

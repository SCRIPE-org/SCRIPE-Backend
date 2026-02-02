using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for create admin command
/// </summary>
public sealed class CreateAdminCommandHandler : ICommandHandler<CreateAdminCommand, string>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _passwordHasher = passwordHasher;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // Validate role exists
        var roleId = _idEncryption.Decrypt(request.RoleId);
        var role = await _roleRepository.GetByIdAsync(roleId, ct);
        if (role == null)
        {
            return Error.NotFound($"Role with ID '{request.RoleId}' not found");
        }

        if (await _adminRepository.UsernameExistsAsync(request.Username, null, ct))
        {
            return Error.Conflict("Username already exists");
        }

        var admin = new Identity.Domain.Entities.Admin
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            PasswordHash = _passwordHasher.Hash(request.Password),
            FirstName = request.FirstName,
            LastName = request.LastName,
            PhoneNumber = request.PhoneNumber,
            Notes = request.Notes,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            TenantId = request.TenantId,
            IsSuperAdmin = request.TenantId == null, // System admin if no tenant
        };

        // Assign the role to the admin (required)
        admin.AdminRoles.Add(new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            RoleId = roleId,
            InheritToChildren = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        });

        await _adminRepository.AddAsync(admin, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(admin.Id);
    }
}


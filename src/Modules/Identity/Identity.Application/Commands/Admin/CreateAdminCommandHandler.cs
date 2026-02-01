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
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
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

        await _adminRepository.AddAsync(admin, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(admin.Id);
    }
}

using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Assign role to admin command
/// </summary>
public sealed record AssignRoleToAdminCommand(
    string AdminId,      // Encrypted
    string RoleId,       // Encrypted
    string? SiteId,      // Encrypted, null = global
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
) : ICommand<bool>;

/// <summary>
/// Handler for assign role to admin command
/// </summary>
public sealed class AssignRoleToAdminCommandHandler : ICommandHandler<AssignRoleToAdminCommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public AssignRoleToAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ISiteRepository siteRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork)
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(AssignRoleToAdminCommand request, CancellationToken ct)
    {
        // Decrypt IDs
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        if (!adminId.HasValue)
            return Error.NotFound("Admin not found");

        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
            return Error.NotFound("Role not found");

        Guid? siteId = null;
        if (!string.IsNullOrEmpty(request.SiteId))
        {
            siteId = _idEncryption.TryDecrypt(request.SiteId);
            if (!siteId.HasValue)
                return Error.NotFound("Site not found");
        }

        // Validate entities exist
        var admin = await _adminRepository.GetByIdAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound("Admin not found");

        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct);
        if (role == null)
            return Error.NotFound("Role not found");

        if (siteId.HasValue)
        {
            var site = await _siteRepository.GetByIdAsync(siteId.Value, ct);
            if (site == null)
                return Error.NotFound("Site not found");
        }

        // Check if already assigned
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (adminWithRoles?.AdminRoles.Any(ar => ar.RoleId == roleId.Value && ar.SiteId == siteId) == true)
        {
            return Error.Conflict("Role already assigned to this admin for this site");
        }

        // Create assignment
        var adminRole = new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminId.Value,
            RoleId = roleId.Value,
            SiteId = siteId,
            InheritToChildren = request.InheritToChildren,
            ExpiresAt = request.ExpiresAt,
            AssignedBy = _currentUser.Id,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        admin.AdminRoles.Add(adminRole);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}

/// <summary>
/// Remove role from admin command
/// </summary>
public sealed record RemoveRoleFromAdminCommand(
    string AdminId,
    string RoleId,
    string? SiteId
) : ICommand<bool>;

public sealed class RemoveRoleFromAdminCommandHandler : ICommandHandler<RemoveRoleFromAdminCommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public RemoveRoleFromAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(RemoveRoleFromAdminCommand request, CancellationToken ct)
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        Guid? siteId = string.IsNullOrEmpty(request.SiteId) ? null : _idEncryption.TryDecrypt(request.SiteId);

        if (!adminId.HasValue || !roleId.HasValue)
            return Error.NotFound("Invalid IDs");

        var admin = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound("Admin not found");

        var assignment = admin.AdminRoles.FirstOrDefault(ar => ar.RoleId == roleId.Value && ar.SiteId == siteId);
        if (assignment == null)
            return Error.NotFound("Role assignment not found");

        admin.AdminRoles.Remove(assignment);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}

public sealed class AssignRoleToAdminCommandValidator : AbstractValidator<AssignRoleToAdminCommand>
{
    public AssignRoleToAdminCommandValidator()
    {
        RuleFor(x => x.AdminId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
    }
}

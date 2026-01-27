using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for remove role from admin command
/// </summary>
public sealed class RemoveRoleFromAdminCommandHandler
    : ICommandHandler<RemoveRoleFromAdminCommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public RemoveRoleFromAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(RemoveRoleFromAdminCommand request, CancellationToken ct)
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        Guid? tenantId = string.IsNullOrEmpty(request.TenantId)
            ? null
            : _idEncryption.TryDecrypt(request.TenantId);

        if (!adminId.HasValue || !roleId.HasValue)
            return Error.NotFound("Invalid IDs");

        var admin = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound("Admin not found");

        var assignment = admin.AdminRoles.FirstOrDefault(ar =>
            ar.RoleId == roleId.Value && ar.TenantId == tenantId
        );
        if (assignment == null)
            return Error.NotFound("Role assignment not found");

        admin.AdminRoles.Remove(assignment);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Events;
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
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;

    public RemoveRoleFromAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork,
        IRoleAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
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

        // Audit log the role removal
        await _auditService.LogRoleRemovalAsync(new RoleRemovalAuditEvent(
            AdminId: adminId.Value,
            RoleId: roleId.Value,
            TenantId: tenantId,
            RemovedBy: _currentUser.Id,
            OccurredAt: DateTime.UtcNow
        ), ct);

        return true;
    }
}


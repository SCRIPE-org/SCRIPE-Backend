using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for ChangeAdminPasswordCommand
/// </summary>
public sealed class ChangeAdminPasswordCommandHandler : ICommandHandler<ChangeAdminPasswordCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;

    public ChangeAdminPasswordCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
    }

    public async Task<Result> Handle(ChangeAdminPasswordCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.AdminId);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid admin ID");
        }

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            var adminTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.Value)
                .ToList();

            if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            {
                return Error.NotFound("Admin not found");
            }

            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound("Admin not found");
            }

            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound("Admin not found");
            }
        }

        // Verify current password
        if (!_passwordHasher.Verify(request.CurrentPassword, admin.PasswordHash))
        {
            return Error.Validation("Current password is incorrect");
        }

        admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = id, Username = admin.Username }
            ),
            ct
        );

        return Result.Success();
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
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
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public ChangeAdminPasswordCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result> Handle(ChangeAdminPasswordCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.AdminId);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        // Verify current password
        if (!_passwordHasher.Verify(request.CurrentPassword, admin.PasswordHash))
        {
            return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        // If 2FA is enabled, require a valid code
        if (admin.IsTwoFactorEnabled)
        {
            if (string.IsNullOrEmpty(request.TwoFactorCode))
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeRequired,
                    _l["twoFactor.codeRequired"]
                );
            }

            if (
                string.IsNullOrEmpty(admin.TwoFactorSecret)
                || !_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode)
            )
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        admin.PasswordLastChanged = DateTime.UtcNow;
        admin.MustChangePassword = false; // Clear forced change flag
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

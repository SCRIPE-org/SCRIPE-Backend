using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler to confirm 2FA setup.
/// Verifies the code and enables 2FA if valid.
/// </summary>
public sealed class Confirm2FACommandHandler : ICommandHandler<Confirm2FACommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public Confirm2FACommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(Confirm2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (admin.IsTwoFactorEnabled)
        {
            return Error.Conflict(
                ErrorCodes.TwoFactorAlreadyEnabled,
                _l["twoFactor.alreadyEnabled"]
            );
        }

        if (string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotInitiated, _l["twoFactor.notInitiated"]);
        }

        // Verify the code
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.Code))
        {
            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        // Enable 2FA
        admin.IsTwoFactorEnabled = true;

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorEnabled,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    Stage = "Confirmed",
                }
            ),
            ct
        );

        return true;
    }
}

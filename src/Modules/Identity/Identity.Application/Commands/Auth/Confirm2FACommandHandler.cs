using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public Confirm2FACommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IUnitOfWork unitOfWork,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result<bool>> Handle(Confirm2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        if (admin.IsTwoFactorEnabled)
        {
            return Error.Conflict("2FA is already enabled");
        }

        if (string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation("2FA setup has not been initiated. Call Enable2FA first.");
        }

        // Verify the code
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.Code))
        {
            return Error.Validation("Invalid 2FA code. Please try again.");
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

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
/// Handler for disabling 2FA.
/// </summary>
public sealed class Disable2FACommandHandler : ICommandHandler<Disable2FACommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public Disable2FACommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result<bool>> Handle(Disable2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Verify password for security
        if (!_passwordHasher.Verify(request.Password, admin.PasswordHash))
        {
            return Error.Unauthorized("Invalid password");
        }

        if (!admin.IsTwoFactorEnabled)
        {
            return Error.Validation("2FA is not enabled");
        }

        // Clear 2FA data
        admin.IsTwoFactorEnabled = false;
        admin.TwoFactorSecret = null;
        admin.BackupCodesJson = null;
        admin.LastTwoFactorCodeUsed = null;
        admin.LastTwoFactorCodeUsedAt = null;

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorDisabled,
            JsonSerializer.Serialize(new { AdminId = admin.Id, Username = admin.Username }),
            ct
        );

        return true;
    }
}

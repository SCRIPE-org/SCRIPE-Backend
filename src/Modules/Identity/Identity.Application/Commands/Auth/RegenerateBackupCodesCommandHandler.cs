using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="RegenerateBackupCodesCommand"/>.
/// </summary>
public sealed class RegenerateBackupCodesCommandHandler
    : IRequestHandler<RegenerateBackupCodesCommand, Result<IReadOnlyList<string>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateBackupCodesCommandHandler"/> class.
    /// </summary>
    public RegenerateBackupCodesCommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    /// <summary>
    /// Verifies the caller's TOTP code and generates fresh single-use backup codes.
    /// </summary>
    public async Task<Result<IReadOnlyList<string>>> Handle(
        RegenerateBackupCodesCommand request,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);
        }

        // Verify identity with current 2FA code
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode))
        {
            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        // Generate new backup codes
        var backupCodes = Enumerable
            .Range(0, 10)
            .Select(_ => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant())
            .ToList();

        // Hash and store
        var hashedCodes = backupCodes.Select(code => _passwordHasher.Hash(code)).ToList();

        admin.BackupCodesJson = System.Text.Json.JsonSerializer.Serialize(hashedCodes);
        admin.AdvanceRowVersion();
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BackupCodesRegenerated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, CodesGenerated = backupCodes.Count }
            ),
            ct
        );

        return Result.Success<IReadOnlyList<string>>(backupCodes);
    }
}

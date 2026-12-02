using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Identity.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="RegenerateBackupCodesCommand"/>.
/// </summary>
public sealed class RegenerateBackupCodesCommandHandler
    : IRequestHandler<RegenerateBackupCodesCommand, Result<IReadOnlyList<string>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateBackupCodesCommandHandler"/> class.
    /// </summary>
    public RegenerateBackupCodesCommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Verifies the caller's TOTP code and generates fresh single-use backup codes.
    /// </summary>
    public async Task<Result<IReadOnlyList<string>>> Handle(
        RegenerateBackupCodesCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (
            _currentUser?.Id is { } callerId
            && callerId != Guid.Empty
            && callerId != request.AdminId
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "admin",
            request.AdminId,
            _distributedLock,
            ct
        );

        var admin =
            await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(request.AdminId, ct)
            ?? await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (admin.IsDeleted || !admin.IsActive)
        {
            return Error.Forbidden(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);
        }

        // Verify identity with current 2FA code, monotonic time-step replay guard, and lockout tracking
        var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
            admin,
            request.TwoFactorCode,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            return Error.Validation(
                ErrorCodes.TwoFactorCodeAlreadyUsed,
                _l["twoFactor.codeAlreadyUsed"]
            );
        }

        if (totpStatus != TotpVerificationStatus.Valid)
        {
            await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
                admin,
                admin.TenantId,
                "Invalid TOTP code during backup code regeneration",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        admin.ResetFailedAttempts();

        // Generate new backup codes using the exact same BackupCodes/SHA-256 format Verify2FA checks
        var backupCodes = _tfaService.GenerateBackupCodes(10);
        var hashedCodes = backupCodes.Select(_tfaService.HashBackupCode).ToList();

        admin.BackupCodesJson = BackupCodes.Create(hashedCodes).Serialize();
        admin.AdvanceRowVersion();
        _adminRepository.Update(admin);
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

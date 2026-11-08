// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handler for <see cref="UpsertAccountCredentialCommand"/>.
/// Adds a coaching license / SafeSport clearance or updates the administrator's Digital Approval Seal &amp; Signing PIN.
/// </summary>
public sealed class UpsertAccountCredentialCommandHandler
    : IRequestHandler<UpsertAccountCredentialCommand, Result<Guid>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public UpsertAccountCredentialCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(
        UpsertAccountCredentialCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;

        if (string.Equals(p.Action, "seal", StringComparison.OrdinalIgnoreCase))
        {
            var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, _currentUser.TenantId, ct);
            if (!string.IsNullOrWhiteSpace(p.DigitalSealSvg))
            {
                secProfile.DigitalSealSvg = p.DigitalSealSvg;
            }
            if (!string.IsNullOrWhiteSpace(p.SigningPin))
            {
                secProfile.SigningPinHash = SovereignAccountSecurityEvaluator.HashSha256(p.SigningPin.Trim());
            }
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogSecurityEventAsync("SOVEREIGN_APPROVAL_SEAL_UPDATED", $"{{\"adminId\":\"{adminId}\"}}", ct);
            return secProfile.Id;
        }

        var cred = new AdminCredential
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = _currentUser.TenantId,
            Category = string.IsNullOrWhiteSpace(p.Category) ? "CoachingLicense" : p.Category,
            IssuingBody = string.IsNullOrWhiteSpace(p.IssuingBody) ? "UEFA" : p.IssuingBody,
            CredentialTitle = string.IsNullOrWhiteSpace(p.CredentialTitle) ? "UEFA Coaching License" : p.CredentialTitle,
            CertificateNumber = string.IsNullOrWhiteSpace(p.CertificateNumber) ? $"LIC-{DateTime.UtcNow:yyyyMMdd}" : p.CertificateNumber,
            IssuedAtUtc = p.IssuedAtUtc ?? DateTime.UtcNow,
            ExpiresAtUtc = p.ExpiresAtUtc ?? DateTime.UtcNow.AddYears(2),
            VerificationStatus = "Verified",
            StadiumZonesJson = string.IsNullOrWhiteSpace(p.StadiumZonesJson) ? "[\"Pitch-Side\",\"Tactical Box\"]" : p.StadiumZonesJson,
            CreatedAt = DateTime.UtcNow,
        };

        await _sovereignRepository.AddCredentialAsync(cred, ct);
        await _auditService.LogSecurityEventAsync("SOVEREIGN_CREDENTIAL_ADDED", $"{{\"credentialId\":\"{cred.Id}\"}}", ct);
        return cred.Id;
    }
}

/// <summary>
/// Handler for <see cref="DeleteAccountCredentialCommand"/>.
/// </summary>
public sealed class DeleteAccountCredentialCommandHandler
    : IRequestHandler<DeleteAccountCredentialCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ICurrentUser _currentUser;

    public DeleteAccountCredentialCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _securityEvaluator = securityEvaluator;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteAccountCredentialCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var check = await _securityEvaluator.VerifyMutationPostureAsync(
            _currentUser.Id.Value,
            _currentUser.TenantId,
            false,
            true,
            ct
        );
        if (check.IsFailure)
        {
            return check;
        }

        var deleted = await _sovereignRepository.DeleteCredentialAsync(_currentUser.Id.Value, request.CredentialId, ct);
        return deleted
            ? Result.Success()
            : Error.NotFound(ErrorCodes.NotFound, "Credential not found.");
    }
}

/// <summary>
/// Handler for <see cref="UpdateAccountSecurityCommand"/>.
/// Handles Travel Shield, CIDR Geo-Fencing, Duress PIN setup, Sudo verification, and Emergency Account Lockdown.
/// </summary>
public sealed class UpdateAccountSecurityCommandHandler
    : IRequestHandler<UpdateAccountSecurityCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountSecurityCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _securityEvaluator = securityEvaluator;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountSecurityCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;

        // Check if SudoVerificationPin is actually the Silent Duress Canary PIN
        if (!string.IsNullOrWhiteSpace(p.SudoVerificationPin))
        {
            var isDuress = await _securityEvaluator.EvaluateSilentDuressCanaryAsync(
                adminId,
                _currentUser.TenantId,
                p.SudoVerificationPin,
                null,
                ct
            );
            if (isDuress)
            {
                // Return plausible success so a coerced user is never endangered
                return Result.Success();
            }
            _securityEvaluator.GrantSudoSession(adminId);
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, _currentUser.TenantId, ct);

        if (string.Equals(p.LockdownConfirmation, "LOCKDOWN", StringComparison.Ordinal))
        {
            secProfile.TravelShieldEnabled = true;
            secProfile.TravelShieldExpiresAtUtc = DateTime.UtcNow.AddDays(7);
            var activeSessions = await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct);
            foreach (var session in activeSessions.Skip(1))
            {
                session.Revoke("EMERGENCY-LOCKDOWN");
            }
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogSecurityEventAsync("SOVEREIGN_EMERGENCY_LOCKDOWN_EXECUTED", $"{{\"adminId\":\"{adminId}\"}}", ct);
            return Result.Success();
        }

        if (p.TravelShieldEnabled.HasValue)
        {
            secProfile.TravelShieldEnabled = p.TravelShieldEnabled.Value;
            secProfile.TravelShieldExpiresAtUtc = p.TravelShieldEnabled.Value
                ? (p.TravelShieldExpiresAtUtc ?? DateTime.UtcNow.AddHours(48))
                : null;
        }

        if (p.AllowedCidrs is not null)
        {
            secProfile.AllowedCidrsJson = JsonSerializer.Serialize(p.AllowedCidrs);
        }

        if (!string.IsNullOrWhiteSpace(p.DuressPin))
        {
            secProfile.DuressPinHash = SovereignAccountSecurityEvaluator.HashSha256(p.DuressPin.Trim());
        }

        await _unitOfWork.SaveChangesAsync(ct);
        await _auditService.LogSecurityEventAsync("SOVEREIGN_SECURITY_POSTURE_UPDATED", $"{{\"adminId\":\"{adminId}\"}}", ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for <see cref="UpsertAccountDeviceCommand"/>.
/// </summary>
public sealed class UpsertAccountDeviceCommandHandler
    : IRequestHandler<UpsertAccountDeviceCommand, Result<Guid>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public UpsertAccountDeviceCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(UpsertAccountDeviceCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;

        if (string.Equals(p.Action, "sync", StringComparison.OrdinalIgnoreCase) && p.DeviceId.HasValue)
        {
            var synced = await _sovereignRepository.DeleteOrSyncDeviceAsync(adminId, p.DeviceId.Value, true, ct);
            return synced
                ? p.DeviceId.Value
                : Error.NotFound(ErrorCodes.NotFound, "Field device not found.");
        }

        var device = new AdminDevice
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = _currentUser.TenantId,
            DeviceName = string.IsNullOrWhiteSpace(p.DeviceName) ? "Pitch-Side iPad Pro" : p.DeviceName,
            DeviceCategory = string.IsNullOrWhiteSpace(p.DeviceCategory) ? "PitchTablet" : p.DeviceCategory,
            PlatformOs = string.IsNullOrWhiteSpace(p.PlatformOs) ? "iPadOS 18.3 Sovereign MDM" : p.PlatformOs,
            HardwareFingerprint = string.IsNullOrWhiteSpace(p.HardwareFingerprint) ? $"FP-{Guid.NewGuid():N}"[..20].ToUpperInvariant() : p.HardwareFingerprint,
            PostureScore = 97,
            IsTrusted = true,
            LastOfflineSyncAtUtc = DateTime.UtcNow,
            OfflinePackagesJson = string.IsNullOrWhiteSpace(p.OfflinePackagesJson)
                ? "[\"SquadRosters\",\"MedicalCards\",\"TacticalBoards\"]"
                : p.OfflinePackagesJson,
            CreatedAt = DateTime.UtcNow,
        };

        await _sovereignRepository.AddDeviceAsync(device, ct);
        return device.Id;
    }
}

/// <summary>
/// Handler for <see cref="DeleteAccountDeviceCommand"/>.
/// </summary>
public sealed class DeleteAccountDeviceCommandHandler
    : IRequestHandler<DeleteAccountDeviceCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public DeleteAccountDeviceCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteAccountDeviceCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var removed = await _sovereignRepository.DeleteOrSyncDeviceAsync(_currentUser.Id.Value, request.DeviceId, false, ct);
        return removed
            ? Result.Success()
            : Error.NotFound(ErrorCodes.NotFound, "Field device not found.");
    }
}

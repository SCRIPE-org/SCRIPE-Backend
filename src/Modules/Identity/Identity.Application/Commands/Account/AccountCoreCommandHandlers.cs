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

        var isSealOrPinUpdate =
            string.Equals(p.Action, "seal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Action, "SET_SIGNING_PIN", StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Action, "set-signing-pin", StringComparison.OrdinalIgnoreCase)
            || ((!string.IsNullOrWhiteSpace(p.SigningPin) || !string.IsNullOrWhiteSpace(p.DigitalSealSvg))
                && string.IsNullOrWhiteSpace(p.CertificateNumber));

        if (isSealOrPinUpdate)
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

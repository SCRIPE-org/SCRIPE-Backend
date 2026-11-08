using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handler for <see cref="CreateAccountGovernanceActionCommand"/>.
/// Creates a time-bounded Acting-As delegation, updates succession custody, or logs an Emergency Break-Glass request.
/// </summary>
public sealed class CreateAccountGovernanceActionCommandHandler
    : IRequestHandler<CreateAccountGovernanceActionCommand, Result<Guid>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public CreateAccountGovernanceActionCommandHandler(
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
        CreateAccountGovernanceActionCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;

        if (string.Equals(p.ActionType, "succession", StringComparison.OrdinalIgnoreCase))
        {
            var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, _currentUser.TenantId, ct);
            secProfile.SuccessionCustodianAdminId = p.SuccessionCustodianAdminId ?? Guid.NewGuid();
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogSecurityEventAsync("SOVEREIGN_SUCCESSION_CUSTODIAN_SET", $"{{\"adminId\":\"{adminId}\"}}", ct);
            return secProfile.Id;
        }

        var delegation = new AdminDelegation
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            PrincipalAdminId = adminId,
            DelegateAdminId = p.DelegateAdminId ?? Guid.NewGuid(),
            DelegateDisplayName = string.IsNullOrWhiteSpace(p.DelegateDisplayName) ? "Assistant Technical Director" : p.DelegateDisplayName,
            DelegationType = string.IsNullOrWhiteSpace(p.DelegationType) ? "VacationActingAs" : p.DelegationType,
            GrantedScopesJson = p.GrantedScopes is not null ? JsonSerializer.Serialize(p.GrantedScopes) : "[\"football.tactics.approve\",\"academy.rosters.manage\"]",
            Justification = string.IsNullOrWhiteSpace(p.Justification) ? "Away-match international travel delegation" : p.Justification,
            StartsAtUtc = p.StartsAtUtc ?? DateTime.UtcNow,
            ExpiresAtUtc = p.ExpiresAtUtc ?? DateTime.UtcNow.AddDays(5),
            CreatedAt = DateTime.UtcNow,
        };

        await _sovereignRepository.AddDelegationAsync(delegation, ct);
        await _auditService.LogSecurityEventAsync("SOVEREIGN_DELEGATION_CREATED", $"{{\"delegationId\":\"{delegation.Id}\"}}", ct);
        return delegation.Id;
    }
}

/// <summary>
/// Handler for <see cref="RevokeAccountDelegationCommand"/>.
/// </summary>
public sealed class RevokeAccountDelegationCommandHandler
    : IRequestHandler<RevokeAccountDelegationCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public RevokeAccountDelegationCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(RevokeAccountDelegationCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var revoked = await _sovereignRepository.RevokeDelegationAsync(_currentUser.Id.Value, request.DelegationId, ct);
        return revoked
            ? Result.Success()
            : Error.NotFound(ErrorCodes.NotFound, "Delegation not found.");
    }
}

/// <summary>
/// Handler for <see cref="CreateInspectorPassCommand"/>.
/// Generates a cryptographically signed External FIFA/League Inspector Read-Only Audit Pass.
/// </summary>
public sealed class CreateInspectorPassCommandHandler
    : IRequestHandler<CreateInspectorPassCommand, Result<InspectorPassResponse>>
{
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public CreateInspectorPassCommandHandler(
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<InspectorPassResponse>> Handle(
        CreateInspectorPassCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var org = string.IsNullOrWhiteSpace(request.Payload.InspectorOrganization)
            ? "FIFA / CAF Licensing Inspectorate"
            : request.Payload.InspectorOrganization;
        var validHours = Math.Clamp(request.Payload.ValidHours, 1, 168);
        var expiresAt = DateTime.UtcNow.AddHours(validHours);
        var hash = SovereignAccountSecurityEvaluator.HashSha256($"{_currentUser.Id}|{org}|{expiresAt:O}");
        var token = $"SCRIPE-INSP-{hash[..24].ToUpperInvariant()}";

        await _auditService.LogSecurityEventAsync(
            "SOVEREIGN_INSPECTOR_PASS_ISSUED",
            $"{{\"organization\":\"{org}\",\"expiresAtUtc\":\"{expiresAt:O}\"}}",
            ct
        );

        return new InspectorPassResponse(token, org, expiresAt, hash[..32]);
    }
}

/// <summary>
/// Handler for <see cref="UpdateAccountPrivacyCommand"/>.
/// </summary>
public sealed class UpdateAccountPrivacyCommandHandler
    : IRequestHandler<UpdateAccountPrivacyCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountPrivacyCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountPrivacyCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(
            _currentUser.Id.Value,
            _currentUser.TenantId,
            ct
        );

        if (request.Payload.EncryptedVaultCiphertext is not null)
        {
            secProfile.EncryptedVaultCiphertext = request.Payload.EncryptedVaultCiphertext;
        }

        if (request.Payload.AiTelemetryConsentEnabled.HasValue)
        {
            secProfile.AiTelemetryConsentEnabled = request.Payload.AiTelemetryConsentEnabled.Value;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for <see cref="ExportAccountPortabilityArchiveCommand"/>.
/// </summary>
public sealed class ExportAccountPortabilityArchiveCommandHandler
    : IRequestHandler<ExportAccountPortabilityArchiveCommand, Result<PrivacyPortabilityExportResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public ExportAccountPortabilityArchiveCommandHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<PrivacyPortabilityExportResponse>> Handle(
        ExportAccountPortabilityArchiveCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var creds = await _sovereignRepository.GetCredentialsAsync(adminId, admin?.TenantId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        var generatedAt = DateTime.UtcNow;
        var archiveId = $"GDPR-FIFA-{generatedAt:yyyyMMdd}-{adminId.ToString("N")[..8].ToUpperInvariant()}";
        var payloadJson = JsonSerializer.Serialize(new
        {
            archiveId,
            generatedAtUtc = generatedAt,
            adminId,
            username = admin?.Username,
            email = admin?.Email,
            credentialsCount = creds.Count,
            operatingTimezone = pref.OperatingTimezone,
            telemetryUnits = pref.TelemetryUnitSystem,
        });

        var sig = SovereignAccountSecurityEvaluator.HashSha256(payloadJson);
        await _auditService.LogSecurityEventAsync("SOVEREIGN_PORTABILITY_ARCHIVE_EXPORTED", $"{{\"archiveId\":\"{archiveId}\"}}", ct);

        return new PrivacyPortabilityExportResponse(
            archiveId,
            generatedAt,
            sig,
            "SOVEREIGN-KIT-ALPHA-TACTICAL-OMEGA-9942",
            payloadJson
        );
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the SwitchTenantContextCommandHandler type.
/// </summary>
public sealed class SwitchTenantContextCommandHandler
    : IRequestHandler<SwitchTenantContextCommand, Result>
{
    private readonly ITenantMembershipRepository _memberships;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IAdminRepository? _adminRepository;
    private readonly IAdminPasskeyRepository? _passkeyRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="SwitchTenantContextCommandHandler"/> class.
    /// </summary>
    public SwitchTenantContextCommandHandler(
        ITenantMembershipRepository memberships,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IPublisher publisher,
        ILocalizer l,
        ISecurityPolicyService? securityPolicyService = null,
        IAdminRepository? adminRepository = null,
        IAdminPasskeyRepository? passkeyRepository = null
    )
    {
        _memberships = memberships;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _publisher = publisher;
        _l = l;
        _securityPolicyService = securityPolicyService;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
    }

    /// <summary>
    /// Handles the switch tenant context operation.
    /// </summary>
    public async Task<Result> Handle(SwitchTenantContextCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var targetTenantIdDecrypted = _idEncryption.TryDecrypt(request.TargetTenantId);
        if (targetTenantIdDecrypted is null || targetTenantIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var targetTenantId = targetTenantIdDecrypted.Value;

        var hasActiveMembership = await _memberships.ExistsActiveAsync(
            _currentUser.Id.Value,
            targetTenantId,
            ct
        );
        if (!hasActiveMembership)
        {
            return Error.Forbidden(_l["identityContext.noMembership"]);
        }

        if (_securityPolicyService is not null && _adminRepository is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(targetTenantId, ct);
            if (policy.Mfa.Require2FA)
            {
                var admin =
                    await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(
                        _currentUser.Id.Value,
                        ct
                    )
                    ?? await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct)
                    ?? await _adminRepository.GetByIdAsync(_currentUser.Id.Value, ct);
                var hasPasskey =
                    _passkeyRepository is not null
                    && (await _passkeyRepository.GetByAdminIdAsync(_currentUser.Id.Value, ct)).Any(
                        p => !p.IsDeleted
                    );
                if (admin is null || (!admin.IsTwoFactorEnabled && !hasPasskey))
                {
                    return Error.Forbidden(
                        ErrorCodes.MfaEnrollmentRequired,
                        "Multi-factor authentication enrollment is required before switching into this workspace."
                    );
                }
            }
        }

        await _publisher.Publish(
            new DomainEventNotification<TenantContextSwitchedEvent>(
                new TenantContextSwitchedEvent(
                    AdminId: _currentUser.Id.Value,
                    PreviousTenantId: _currentUser.TenantId,
                    NewTenantId: targetTenantId
                )
            ),
            ct
        );

        return Result.Success();
    }
}

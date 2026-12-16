using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Services;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the RevokeScopedAccessCommandHandler type.
/// </summary>
public sealed class RevokeScopedAccessCommandHandler
    : IRequestHandler<RevokeScopedAccessCommand, Result>
{
    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IAdminRepository? _adminRepository;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly ILogger<RevokeScopedAccessCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeScopedAccessCommandHandler"/> class.
    /// </summary>
    public RevokeScopedAccessCommandHandler(
        IScopeGrantRepository scopeGrants,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache,
        IPublisher publisher,
        ILocalizer l,
        IAdminRepository? adminRepository = null,
        IDataScopeService? dataScopeService = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        ILogger<RevokeScopedAccessCommandHandler>? logger = null
    )
    {
        _scopeGrants = scopeGrants;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
        _publisher = publisher;
        _l = l;
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _scopeCacheStamp = scopeCacheStamp;
        _logger = logger;
    }

    /// <summary>
    /// Handles the revoke scoped access operation.
    /// </summary>
    public async Task<Result> Handle(RevokeScopedAccessCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var grantIdDecrypted = _idEncryption.TryDecrypt(request.GrantId);
        if (grantIdDecrypted is null || grantIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("scopeGrant") }]
            );
        }
        var grantId = grantIdDecrypted.Value;

        var grant = await _scopeGrants.GetByIdAsync(grantId, ct);
        if (grant is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.grantNotFound"]);
        }

        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && grant.GrantedByAdminId != _currentUser.Id.Value
        )
        {
            if (_adminRepository == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.grantNotFound"]);
            }

            var targetAdmin = await _adminRepository.GetWithRolesAsync(grant.AdminId, ct);
            if (targetAdmin is null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.grantNotFound"]);
            }

            if (_dataScopeService != null)
            {
                var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "identity_context.scopes_manage",
                    ct
                );
                if (!AdminMutationScopeGuard.CanMutateAccount(targetAdmin, accessibleTenantIds))
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.grantNotFound"]);
                }
            }
            else if (
                !_currentUser.TenantId.HasValue
                || targetAdmin.TenantId != _currentUser.TenantId
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.grantNotFound"]);
            }
        }

        if (grant.IsRevoked)
        {
            await ScopedAccessFollowUpHelper.ExecuteRevocationFollowUpAsync(
                grant,
                grant.RevokedByAdminId ?? _currentUser.Id.Value,
                _permissionCache,
                _scopeCacheStamp,
                _publisher,
                _logger
            );
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["identityContext.alreadyRevoked"]);
        }

        var revokedByAdminId = _currentUser.Id.Value;
        grant.Revoke(revokedByAdminId, DateTime.UtcNow);
        _scopeGrants.Update(grant);
        await _unitOfWork.SaveChangesAsync(ct);

        await ScopedAccessFollowUpHelper.ExecuteRevocationFollowUpAsync(
            grant,
            revokedByAdminId,
            _permissionCache,
            _scopeCacheStamp,
            _publisher,
            _logger
        );

        return Result.Success();
    }
}

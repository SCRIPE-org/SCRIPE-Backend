using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Command handler for <see cref="RevokeOperationalScopeCommand"/>.
/// </summary>
public sealed class RevokeOperationalScopeCommandHandler
    : IRequestHandler<RevokeOperationalScopeCommand, Result>
{
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly IReadOnlyList<IOperationalScopeTargetOwnershipVerifier> _targetVerifiers;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeOperationalScopeCommandHandler"/> class.
    /// </summary>
    public RevokeOperationalScopeCommandHandler(
        IOperationalScopeGrantRepository grants,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        IEnumerable<IOperationalScopeTargetOwnershipVerifier>? targetVerifiers = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null
    )
    {
        _grants = grants;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _scopeCacheStamp = scopeCacheStamp;
        _targetVerifiers = targetVerifiers?.ToList() ?? [];
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <summary>
    /// Revokes an active operational scope grant within the current tenant.
    /// </summary>
    public async Task<Result> Handle(RevokeOperationalScopeCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var grantId = _ids.TryDecrypt(request.GrantId);
        if (!_currentUser.Id.HasValue || !tenantId.HasValue)
            return Error.Unauthorized();
        if (!_currentUser.HasPermission("identity_context.scopes_manage"))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        if (!grantId.HasValue || grantId.Value == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, _l["entity.invalidId"]);

        var grant = await _grants.GetByIdAsync(grantId.Value, ct);
        if (grant is null || grant.TenantId != tenantId.Value || grant.IsRevoked)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("operationalScopeGrant"));

        var authorizationError =
            grant.TargetKind == OperationalScopeTargetKind.TenantContext
                ? await OperationalScopeAuthorizationHelper.VerifyTenantWideManagementAuthorityAsync(
                    _currentUser,
                    _scopeAccessResolver,
                    tenantId.Value,
                    ct
                )
                : await OperationalScopeAuthorizationHelper.VerifyCallerTargetCeilingAsync(
                    _currentUser,
                    _targetVerifiers,
                    _scopeAccessResolver,
                    tenantId.Value,
                    grant.TargetKind,
                    grant.TargetId,
                    allowMissingTargetWhenTenantWide: true,
                    ct
                );
        if (authorizationError is not null)
            return authorizationError;

        grant.IsRevoked = true;
        grant.RevokedAt = DateTime.UtcNow;
        grant.RevokedByAdminId = _currentUser.Id.Value;
        _grants.Update(grant);
        await _unitOfWork.SaveChangesAsync(ct);
        if (_scopeCacheStamp is not null)
        {
            await _scopeCacheStamp.BumpAsync(grant.AdminId, grant.TenantId, ct);
        }
        return Result.Success();
    }
}

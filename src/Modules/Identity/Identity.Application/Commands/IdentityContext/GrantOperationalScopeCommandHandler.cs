using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Command handler for <see cref="GrantOperationalScopeCommand"/>.
/// </summary>
public sealed partial class GrantOperationalScopeCommandHandler
    : IRequestHandler<GrantOperationalScopeCommand, Result<string>>
{
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IUserRepository _users;
    private readonly ITenantMembershipRepository _memberships;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly IUserPermissionCache? _userPermissions;
    private readonly IReadOnlyList<IOperationalScopeTargetOwnershipVerifier> _targetVerifiers;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    /// <summary>
    /// Initializes a new instance of the <see cref="GrantOperationalScopeCommandHandler"/> class.
    /// </summary>
    public GrantOperationalScopeCommandHandler(
        IOperationalScopeGrantRepository grants,
        IUserRepository users,
        ITenantMembershipRepository memberships,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        IUserPermissionCache? userPermissions = null,
        IEnumerable<IOperationalScopeTargetOwnershipVerifier>? targetVerifiers = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _grants = grants;
        _users = users;
        _memberships = memberships;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _userPermissions = userPermissions;
        _targetVerifiers = targetVerifiers?.ToList() ?? [];
        _scopeAccessResolver = scopeAccessResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    /// <summary>
    /// Grants a tenant-bound operational or tenant-context scope to the target operator.
    /// </summary>
    public async Task<Result<string>> Handle(
        GrantOperationalScopeCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!_currentUser.Id.HasValue || !tenantId.HasValue)
            return Error.Unauthorized();
        if (!_currentUser.HasPermission("identity_context.scopes_manage"))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        var userId = _ids.TryDecrypt(request.UserId);
        var targetId = _ids.TryDecrypt(request.TargetId);
        if (
            !userId.HasValue
            || userId.Value == Guid.Empty
            || !targetId.HasValue
            || targetId.Value == Guid.Empty
        )
            return Error.Validation(ErrorCodes.InvalidId, _l["entity.invalidId"]);
        if (!Enum.IsDefined(request.TargetKind))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "TargetKind" }]
            );
        if (request.ExpiresAt.HasValue && request.ExpiresAt.Value <= DateTime.UtcNow)
            return Error.Validation(
                ErrorCodes.Range,
                _l["validation.invalidValue", new { field = "ExpiresAt" }]
            );
        if (request.Reason?.Trim().Length > 500)
            return Error.Validation(
                ErrorCodes.Range,
                _l["validation.invalidValue", new { field = "Reason" }]
            );

        // Operational-resource grants require a standing membership in this exact tenant.
        // Tenant-context grants are a separate, stricter case: they target only the protected
        // tenantless platform operator and must be bound to this tenant explicitly.
        var isTenantContextGrant = request.TargetKind == OperationalScopeTargetKind.TenantContext;
        if (isTenantContextGrant)
        {
            var tenantAuthorityError =
                await OperationalScopeAuthorizationHelper.VerifyTenantWideManagementAuthorityAsync(
                    _currentUser,
                    _scopeAccessResolver,
                    tenantId.Value,
                    ct
                );
            if (tenantAuthorityError is not null)
                return tenantAuthorityError;

            if (
                targetId.Value != tenantId.Value
                || userId.Value == _currentUser.Id.Value
                || string.IsNullOrWhiteSpace(request.Reason)
                || !request.ExpiresAt.HasValue
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Tenant-context grants require the target tenant, a different authorized platform user, a reason, and an expiry."
                );
            }

            var platformUser = await _users.GetByIdIgnoreFiltersAsync(userId.Value, ct);
            if (
                platformUser is null
                || platformUser.IsDeleted
                || !platformUser.IsActive
                || platformUser.TenantId.HasValue
                || !(await IsEligibleForTenantContextGrantAsync(platformUser, ct))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }
        else
        {
            if (
                userId.Value == _currentUser.Id.Value
                && !OperationalScopeAuthorizationHelper.IsRootScopeAuthority(_currentUser)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Operators cannot grant operational scopes to themselves."
                );
            }

            var targetUser = await _users.GetByIdAsync(userId.Value, ct);
            var hasStandingMembership =
                targetUser?.TenantId == tenantId.Value
                || await _memberships.ExistsActiveAsync(userId.Value, tenantId.Value, ct);
            if (!hasStandingMembership)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

            var targetVerificationError = await VerifyOperationalTargetAndCallerCeilingAsync(
                tenantId.Value,
                request.TargetKind,
                targetId.Value,
                ct
            );
            if (targetVerificationError is not null)
                return targetVerificationError;
        }

        var grant = new OperationalScopeGrant
        {
            Id = Guid.NewGuid(),
            UserId = userId.Value,
            TenantId = tenantId.Value,
            TargetKind = request.TargetKind,
            TargetId = targetId.Value,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            GrantedByUserId = _currentUser.Id.Value,
        };
        await _grants.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        if (_scopeCacheStamp is not null)
        {
            await _scopeCacheStamp.BumpAsync(userId.Value, tenantId.Value, ct);
        }
        return _ids.Encrypt(grant.Id);
    }

    private async Task<bool> IsEligibleForTenantContextGrantAsync(
        DomainUser targetUser,
        CancellationToken ct
    )
    {
        if (targetUser.IsProtected && targetUser.IsSuperUser)
        {
            return true;
        }

        if (_userPermissions is not null)
        {
            var perms = await _userPermissions.GetPermissionsAsync(targetUser.Id, ct);
            if (perms.Contains("tenants.drill_down"))
            {
                return true;
            }
        }

        var userWithRoles = await _users.GetWithRolesAsync(targetUser.Id, ct);
        if (userWithRoles is null)
        {
            return false;
        }

        return userWithRoles.UserRoles.Any(ar =>
            ar.IsActive
            && !ar.IsDeleted
            && ar.Role.RolePermissions.Any(rp =>
                !rp.IsDeleted
                && string.Equals(
                    rp.Permission.Resource,
                    "tenants",
                    StringComparison.OrdinalIgnoreCase
                )
                && string.Equals(
                    rp.Permission.Action,
                    "drill_down",
                    StringComparison.OrdinalIgnoreCase
                )
            )
        );
    }
}

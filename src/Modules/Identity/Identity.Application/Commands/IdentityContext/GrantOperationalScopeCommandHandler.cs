using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Command handler for <see cref="GrantOperationalScopeCommand"/>.
/// </summary>
public sealed partial class GrantOperationalScopeCommandHandler
    : IRequestHandler<GrantOperationalScopeCommand, Result<string>>
{
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IAdminRepository _admins;
    private readonly ITenantMembershipRepository _memberships;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _adminPermissions;
    private readonly IReadOnlyList<IOperationalScopeTargetOwnershipVerifier> _targetVerifiers;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    /// <summary>
    /// Initializes a new instance of the <see cref="GrantOperationalScopeCommandHandler"/> class.
    /// </summary>
    public GrantOperationalScopeCommandHandler(
        IOperationalScopeGrantRepository grants,
        IAdminRepository admins,
        ITenantMembershipRepository memberships,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        IAdminPermissionCache? adminPermissions = null,
        IEnumerable<IOperationalScopeTargetOwnershipVerifier>? targetVerifiers = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _grants = grants;
        _admins = admins;
        _memberships = memberships;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _adminPermissions = adminPermissions;
        _targetVerifiers = targetVerifiers?.ToList() ?? [];
        _scopeAccessResolver = scopeAccessResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    /// <summary>
    /// Grants a tenant-bound operational or tenant-context scope to the target administrator.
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

        var adminId = _ids.TryDecrypt(request.AdminId);
        var targetId = _ids.TryDecrypt(request.TargetId);
        if (
            !adminId.HasValue
            || adminId.Value == Guid.Empty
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
        // tenantless platform administrator and must be bound to this tenant explicitly.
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
                || adminId.Value == _currentUser.Id.Value
                || string.IsNullOrWhiteSpace(request.Reason)
                || !request.ExpiresAt.HasValue
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Tenant-context grants require the target tenant, a different authorized platform admin, a reason, and an expiry."
                );
            }

            var platformAdmin = await _admins.GetByIdIgnoreFiltersAsync(adminId.Value, ct);
            if (
                platformAdmin is null
                || platformAdmin.IsDeleted
                || !platformAdmin.IsActive
                || platformAdmin.TenantId.HasValue
                || !(await IsEligibleForTenantContextGrantAsync(platformAdmin, ct))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }
        else
        {
            if (
                adminId.Value == _currentUser.Id.Value
                && !OperationalScopeAuthorizationHelper.IsRootScopeAuthority(_currentUser)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Administrators cannot grant operational scopes to themselves."
                );
            }

            var targetAdmin = await _admins.GetByIdAsync(adminId.Value, ct);
            var hasStandingMembership =
                targetAdmin?.TenantId == tenantId.Value
                || await _memberships.ExistsActiveAsync(adminId.Value, tenantId.Value, ct);
            if (!hasStandingMembership)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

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
            AdminId = adminId.Value,
            TenantId = tenantId.Value,
            TargetKind = request.TargetKind,
            TargetId = targetId.Value,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            GrantedByAdminId = _currentUser.Id.Value,
        };
        await _grants.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        if (_scopeCacheStamp is not null)
        {
            await _scopeCacheStamp.BumpAsync(adminId.Value, tenantId.Value, ct);
        }
        return _ids.Encrypt(grant.Id);
    }

    private async Task<bool> IsEligibleForTenantContextGrantAsync(
        AdminEntity targetAdmin,
        CancellationToken ct
    )
    {
        if (targetAdmin.IsProtected && targetAdmin.IsSuperAdmin)
        {
            return true;
        }

        if (_adminPermissions is not null)
        {
            var perms = await _adminPermissions.GetPermissionsAsync(targetAdmin.Id, ct);
            if (perms.Contains("tenants.drill_down"))
            {
                return true;
            }
        }

        var adminWithRoles = await _admins.GetWithRolesAsync(targetAdmin.Id, ct);
        if (adminWithRoles is null)
        {
            return false;
        }

        return adminWithRoles.AdminRoles.Any(ar =>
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

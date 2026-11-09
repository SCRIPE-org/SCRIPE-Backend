using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Grants an audited tenant-bound operational or tenant-context scope to an administrator.</summary>
/// <summary>
/// Represents the GrantOperationalScopeCommand type.
/// </summary>
public sealed record GrantOperationalScopeCommand(
    string AdminId,
    OperationalScopeTargetKind TargetKind,
    string TargetId,
    string? Reason,
    DateTime? ExpiresAt
) : ICommand<string>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Represents the RevokeOperationalScopeCommand type.
/// </summary>
public sealed record RevokeOperationalScopeCommand(string GrantId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Represents the GrantOperationalScopeCommandHandler type.
/// </summary>
public sealed class GrantOperationalScopeCommandHandler
    : IRequestHandler<GrantOperationalScopeCommand, Result<string>>
{
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IAdminRepository _admins;
    private readonly ITenantMembershipRepository _memberships;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GrantOperationalScopeCommandHandler(
        IOperationalScopeGrantRepository grants,
        IAdminRepository admins,
        ITenantMembershipRepository memberships,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _grants = grants;
        _admins = admins;
        _memberships = memberships;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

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
            if (
                targetId.Value != tenantId.Value
                || adminId.Value == _currentUser.Id.Value
                || string.IsNullOrWhiteSpace(request.Reason)
                || !request.ExpiresAt.HasValue
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Tenant-context grants require the target tenant, a different protected platform admin, a reason, and an expiry."
                );
            }

            var protectedAdmin = await _admins.GetByIdIgnoreFiltersAsync(adminId.Value, ct);
            if (
                protectedAdmin is null
                || protectedAdmin.IsDeleted
                || !protectedAdmin.IsActive
                || !protectedAdmin.IsProtected
                || !protectedAdmin.IsSuperAdmin
                || protectedAdmin.TenantId.HasValue
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }
        else
        {
            var targetAdmin = await _admins.GetByIdAsync(adminId.Value, ct);
            var hasStandingMembership =
                targetAdmin?.TenantId == tenantId.Value
                || await _memberships.ExistsActiveAsync(adminId.Value, tenantId.Value, ct);
            if (!hasStandingMembership)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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
        return _ids.Encrypt(grant.Id);
    }
}

/// <summary>
/// Represents the RevokeOperationalScopeCommandHandler type.
/// </summary>
public sealed class RevokeOperationalScopeCommandHandler
    : IRequestHandler<RevokeOperationalScopeCommand, Result>
{
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public RevokeOperationalScopeCommandHandler(
        IOperationalScopeGrantRepository grants,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _grants = grants;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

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

        grant.IsRevoked = true;
        grant.RevokedAt = DateTime.UtcNow;
        grant.RevokedByAdminId = _currentUser.Id.Value;
        _grants.Update(grant);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

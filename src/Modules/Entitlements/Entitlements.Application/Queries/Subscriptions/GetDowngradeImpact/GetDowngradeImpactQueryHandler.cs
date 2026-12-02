using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>Handler for GetDowngradeImpactQuery.</summary>
/// <summary>
/// Represents the GetDowngradeImpactQueryHandler type.
/// </summary>
public sealed class GetDowngradeImpactQueryHandler
    : IRequestHandler<GetDowngradeImpactQuery, Result<DowngradeImpactReport>>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDowngradeImpactValidator _validator;
    private readonly ICurrentUser? _currentUser;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public GetDowngradeImpactQueryHandler(
        IIdEncryptionService idEncryption,
        IDowngradeImpactValidator validator,
        ICurrentUser? currentUser = null,
        IPermissionChecker? permissionChecker = null,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _idEncryption = idEncryption;
        _validator = validator;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<DowngradeImpactReport>> Handle(
        GetDowngradeImpactQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser is null || !_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");

        if (
            _currentUser.IsMembershipContext
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("subscriptions.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Missing required permission: subscriptions.view."
            );
        }

        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = _idEncryption.TryDecrypt(request.TargetEditionId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
        )
            return Error.NotFound("ENTITY_INVALID_ID", "Invalid tenant or edition ID.");

        var tenantId = decryptedTenantId.Value;

        if (
            (
                _currentUser.EffectiveTenantId.HasValue
                && _currentUser.EffectiveTenantId.Value != tenantId
            )
            || (_currentUser.ClaimTenantId.HasValue && _currentUser.ClaimTenantId.Value != tenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to inspect downgrade impact for this tenant."
            );
        }

        if (
            _permissionChecker is not null
            && !await _permissionChecker.CanAccessTenantAsync(tenantId, ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to inspect downgrade impact for this tenant."
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && _tenantInfoResolver is not null)
        {
            var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            if (internalIds.Contains(tenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Internal platform tenant subscriptions are restricted."
                );
            }
        }

        var editionId = decryptedEditionId.Value;

        var report = await _validator.ValidateAsync(tenantId, editionId, ct);
        return report;
    }
}

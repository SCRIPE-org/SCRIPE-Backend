using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.IdentityContext;

public sealed partial class GrantOperationalScopeCommandHandler
{
    private async Task<Error?> VerifyOperationalTargetAndCallerCeilingAsync(
        Guid tenantId,
        OperationalScopeTargetKind targetKind,
        Guid targetId,
        CancellationToken ct
    )
    {
        if (_targetVerifiers.Count == 0)
        {
            return null;
        }

        var kindName = targetKind.ToString();
        OperationalScopeTargetOwnershipResult? matchedResult = null;
        foreach (var verifier in _targetVerifiers)
        {
            var result = await verifier.VerifyAsync(tenantId, kindName, targetId, ct);
            if (result is not null)
            {
                matchedResult = result;
                break;
            }
        }

        if (matchedResult is null || !matchedResult.BelongsToTenant)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Target resource does not exist in the active tenant."
            );
        }

        if (
            _scopeAccessResolver is null
            || _currentUser.IsSystemProtectedAdmin
            || _currentUser.IsSuperAdmin
        )
        {
            return null;
        }

        if (targetKind == OperationalScopeTargetKind.Branch)
        {
            var branchAuthorized = await _scopeAccessResolver.CanAccessBranchAsync(
                tenantId,
                targetId,
                ct: ct
            );
            return branchAuthorized
                ? null
                : Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "You can only grant operational scopes within your own accessible branches."
                );
        }

        if (matchedResult.TargetCoordinates is not { } coords)
        {
            return null;
        }

        var callerCanAccess = targetKind switch
        {
            OperationalScopeTargetKind.Site => (
                await _scopeAccessResolver.GetAccessibleSiteIdsAsync(tenantId, [coords], ct)
            ).Contains(targetId),
            OperationalScopeTargetKind.Facility => (
                await _scopeAccessResolver.GetAccessibleFacilityIdsAsync(tenantId, [coords], ct)
            ).Contains(targetId),
            OperationalScopeTargetKind.Resource => await _scopeAccessResolver.CanAccessAsync(
                tenantId,
                coords,
                ct
            ),
            _ => false,
        };

        return callerCanAccess
            ? null
            : Error.Forbidden(
                ErrorCodes.Forbidden,
                "You cannot grant operational scope outside your own accessible targets."
            );
    }
}

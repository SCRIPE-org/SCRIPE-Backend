using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Shared fail-closed target ownership and caller-ceiling authorization guards for granting and
/// revoking <see cref="Identity.Domain.Entities.OperationalScopeGrant"/> records.
/// </summary>
internal static class OperationalScopeAuthorizationHelper
{
    internal static bool IsRootScopeAuthority(ICurrentUser currentUser) =>
        (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin)
        && !currentUser.IsPersonalAccessToken;

    internal static async Task<Error?> VerifyTenantWideManagementAuthorityAsync(
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeAccessResolver,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (IsRootScopeAuthority(currentUser))
        {
            return null;
        }

        if (
            scopeAccessResolver is not null
            && await scopeAccessResolver.HasTenantWideScopeAsync(tenantId, ct: ct)
        )
        {
            return null;
        }

        return Error.Forbidden(
            ErrorCodes.Forbidden,
            "Tenant-wide scope authority is required for this operational grant operation."
        );
    }

    internal static async Task<Error?> VerifyCallerTargetCeilingAsync(
        ICurrentUser currentUser,
        IReadOnlyList<IOperationalScopeTargetOwnershipVerifier> targetVerifiers,
        IOperationalScopeAccessResolver? scopeAccessResolver,
        Guid tenantId,
        OperationalScopeTargetKind targetKind,
        Guid targetId,
        bool allowMissingTargetWhenTenantWide,
        CancellationToken ct
    )
    {
        var isRoot = IsRootScopeAuthority(currentUser);
        if (allowMissingTargetWhenTenantWide)
        {
            if (
                isRoot
                || (
                    scopeAccessResolver is not null
                    && await scopeAccessResolver.HasTenantWideScopeAsync(tenantId, ct: ct)
                )
            )
            {
                return null;
            }
        }

        if (targetVerifiers.Count == 0)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational target ownership verifiers are required to verify grant boundaries."
            );
        }

        var kindName = targetKind.ToString();
        OperationalScopeTargetOwnershipResult? matchedResult = null;
        foreach (var verifier in targetVerifiers)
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
            return allowMissingTargetWhenTenantWide
                ? Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "You cannot manage operational scope grants outside your own verified targets."
                )
                : Error.NotFound(
                    ErrorCodes.NotFound,
                    "Target resource does not exist in the active tenant."
                );
        }

        if (isRoot)
        {
            return null;
        }

        if (scopeAccessResolver is null)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational scope access resolver is required to verify grant boundaries."
            );
        }

        if (targetKind == OperationalScopeTargetKind.Branch)
        {
            var branchAuthorized = await scopeAccessResolver.CanAccessBranchAsync(
                tenantId,
                targetId,
                ct: ct
            );
            return branchAuthorized
                ? null
                : Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "You can only manage operational scopes within your own accessible branches."
                );
        }

        if (matchedResult.TargetCoordinates is not { } coords)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Target coordinates are required to verify operational grant boundaries."
            );
        }

        var callerCanAccess = targetKind switch
        {
            OperationalScopeTargetKind.Site => (
                await scopeAccessResolver.GetAccessibleSiteIdsAsync(tenantId, [coords], ct)
            ).Contains(targetId),
            OperationalScopeTargetKind.Facility => (
                await scopeAccessResolver.GetAccessibleFacilityIdsAsync(tenantId, [coords], ct)
            ).Contains(targetId),
            OperationalScopeTargetKind.Resource => await scopeAccessResolver.CanAccessAsync(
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
                "You cannot manage operational scope outside your own accessible targets."
            );
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that opens a narrow, request-scoped
/// <see cref="RlsElevationReason.PlatformCrossTenant"/> elevation strictly for verified Platform
/// Admins (<c>IsAuthenticated &amp;&amp; IsAdmin &amp;&amp; ClaimTenantId == null &amp;&amp; !IsMembershipContext</c>)
/// executing an opted-in <see cref="IPlatformEntitlementsRlsRequest"/> with the required
/// <c>PlatformOnly</c> permission. Tenant-scoped admins, standing-membership sessions, end-users,
/// and unauthenticated callers never receive elevation and remain fenced by DB-RLS.
/// </summary>
public sealed class PlatformEntitlementsRlsElevationBehavior<TRequest, TResponse>(
    ICurrentUser? currentUser = null,
    IRlsElevationScope? rlsElevation = null
) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct
    )
    {
        if (request is not IPlatformEntitlementsRlsRequest platformRequest)
            return await next();

        var isAuthorizedPlatformAdmin =
            currentUser
                is {
                    IsAuthenticated: true,
                    IsAdmin: true,
                    ClaimTenantId: null,
                    IsMembershipContext: false,
                }
            && (platformRequest.AllowDuringDrillDown || !currentUser.EffectiveTenantId.HasValue)
            && (
                currentUser.IsSystemProtectedAdmin
                || currentUser.HasPermission(platformRequest.RequiredPlatformPermission)
            );

        using var rlsScope = isAuthorizedPlatformAdmin
            ? rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                $"PlatformEntitlements.{typeof(TRequest).Name} ({platformRequest.RequiredPlatformPermission})"
            )
            : null;

        return await next();
    }
}

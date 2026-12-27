using Core.Application.Abstractions;
using Core.Application.Authorization;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions;

/// <summary>Only the signed customer subject in its own tenant may use self-service.</summary>
internal static class SubscriptionOwner
{
    public static bool Matches(ICurrentUser actor, Guid tenantId, Guid customerAccountId) =>
        actor.IsAuthenticated
        && actor.GetClaim(AccountPrincipalTypes.ClaimName) == AccountPrincipalTypes.CustomerAccount
        && !actor.IsOperationalUser
        && !actor.IsImpersonating
        && tenantId != Guid.Empty
        && customerAccountId != Guid.Empty
        && actor.Id == customerAccountId
        && actor.ClaimTenantId == tenantId
        && actor.EffectiveTenantId == tenantId;
}

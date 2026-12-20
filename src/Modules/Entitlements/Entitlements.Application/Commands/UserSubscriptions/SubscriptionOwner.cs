using Core.Application.Abstractions;

namespace Entitlements.Application.Commands.UserSubscriptions;

/// <summary>Only the signed customer subject in its own tenant may use self-service.</summary>
internal static class SubscriptionOwner
{
    public static bool Matches(ICurrentUser actor, Guid tenantId, Guid customerAccountId) =>
        actor.IsAuthenticated
        && actor.GetClaim("principal_type") == "customer_account"
        && !actor.IsAdmin
        && !actor.IsImpersonating
        && tenantId != Guid.Empty
        && customerAccountId != Guid.Empty
        && actor.Id == customerAccountId
        && actor.ClaimTenantId == tenantId
        && actor.EffectiveTenantId == tenantId;
}

using Core.Application.Abstractions;

namespace Core.Application.Features.Webhooks;

/// <summary>Webhook management is owner-scoped. Event fan-out has a separate policy.</summary>
public static class WebhookManagementScope
{
    /// <summary>Resolves the authorized tenant context, or null for the platform.</summary>
    public static Guid? Resolve(ICurrentUser user) =>
        user.ContextTenantId ?? user.EffectiveTenantId ?? user.TenantId;

    /// <summary>A platform caller must enter a tenant context to manage that tenant's hooks.</summary>
    public static bool Matches(ICurrentUser? user, Guid? ownerTenantId)
    {
        if (user is null || ownerTenantId == Guid.Empty || Resolve(user) != ownerTenantId)
            return false;

        return ownerTenantId.HasValue || (user.IsSystemProtectedUser && !user.ClaimTenantId.HasValue);
    }
}

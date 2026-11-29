namespace Core.Application.Abstractions;

/// <summary>
/// Resolves active cross-tenant membership authorization and target-tenant permission intersections
/// without mutating the caller's cached home-tenant permissions.
/// </summary>
public interface ITenantMembershipContextResolver
{
    /// <summary>
    /// Returns the scoped roles and target-tenant-entitled permissions when the administrator holds
    /// an active, non-expired membership for an active, non-deleted, non-suspended target tenant; otherwise <see langword="null"/>.
    /// </summary>
    /// <param name="adminId">The administrator identifier.</param>
    /// <param name="targetTenantId">The target tenant identifier requested via <c>X-Tenant-Context</c>.</param>
    /// <param name="ct">A cancellation token.</param>
    Task<TenantMembershipSecurityContext?> ResolveAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    );
}

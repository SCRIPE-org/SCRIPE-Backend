using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// TenantMembership repository interface.
/// Handles standing cross-tenant access grants for users.
/// </summary>
public interface ITenantMembershipRepository : IRepository<TenantMembership, Guid>
{
    /// <summary>
    /// Get all non-expired, non-deleted memberships for a user (their accessible tenants
    /// beyond their home tenant).
    /// </summary>
    Task<IReadOnlyList<TenantMembership>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Gets a membership record for a specific operator and member tenant pair.</summary>
    Task<TenantMembership?> GetByUserAndTenantAsync(
        Guid userId,
        Guid memberTenantId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an active membership exists for an operator and tenant pair.</summary>
    Task<bool> ExistsActiveAsync(Guid userId, Guid memberTenantId, CancellationToken ct = default);
}

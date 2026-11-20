using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// TenantMembership repository interface.
/// Handles standing cross-tenant access grants for admins.
/// </summary>
public interface ITenantMembershipRepository : IRepository<TenantMembership, Guid>
{
    /// <summary>
    /// Get all non-expired, non-deleted memberships for an admin (their accessible tenants
    /// beyond their home tenant).
    /// </summary>
    Task<IReadOnlyList<TenantMembership>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Gets a membership record for a specific administrator and member tenant pair.</summary>
    Task<TenantMembership?> GetByAdminAndTenantAsync(
        Guid adminId,
        Guid memberTenantId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an active membership exists for an administrator and tenant pair.</summary>
    Task<bool> ExistsActiveAsync(Guid adminId, Guid memberTenantId, CancellationToken ct = default);
}

using Core.Domain.Entities;

namespace Core.Application.Abstractions;

/// <summary>
/// Repository for managing data retention policies.
/// </summary>
public interface IRetentionPolicyRepository
{
    /// <summary>
    /// Gets all retention policies for a tenant, including platform defaults.
    /// Tenant policies override platform defaults for the same entity type.
    /// </summary>
    Task<IReadOnlyList<RetentionPolicy>> GetEffectivePoliciesAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the retention policy for a specific entity type and tenant.
    /// Falls back to platform default if no tenant-specific policy exists.
    /// </summary>
    Task<RetentionPolicy?> GetPolicyAsync(
        string entityType,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates or updates a retention policy.
    /// </summary>
    Task<RetentionPolicy> UpsertPolicyAsync(
        RetentionPolicy policy,
        CancellationToken ct = default
    );

    /// <summary>
    /// Deletes a tenant-specific policy override (falls back to platform default).
    /// </summary>
    Task DeletePolicyAsync(Guid policyId, CancellationToken ct = default);

    /// <summary>
    /// Gets all entity types that have expired data according to their retention policies.
    /// Used by RetentionEnforcementJob.
    /// </summary>
    Task<IReadOnlyList<RetentionPolicy>> GetExpiredPoliciesAsync(
        CancellationToken ct = default
    );
}

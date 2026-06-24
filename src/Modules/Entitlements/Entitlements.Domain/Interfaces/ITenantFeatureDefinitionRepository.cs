using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling tenant feature definition repository actions.
/// </summary>
public interface ITenantFeatureDefinitionRepository : IRepository<TenantFeatureDefinition, Guid>
{
    /// <summary>
    /// Get paginated list of feature definitions for a specific tenant.
    /// </summary>
    Task<(IReadOnlyList<TenantFeatureDefinition> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        string? category = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all active feature definitions for a tenant (for dropdown/picker in plan builder).
    /// </summary>
    Task<IReadOnlyList<TenantFeatureDefinition>> GetAllActiveAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check whether a feature key already exists for a tenant (uniqueness validation).
    /// </summary>
    Task<bool> KeyExistsAsync(
        Guid tenantId,
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a feature definition is referenced by any TenantPlanFeature records.
    /// Used to block deletion of referenced definitions.
    /// </summary>
    Task<bool> IsReferencedByPlansAsync(Guid definitionId, CancellationToken ct = default);
}

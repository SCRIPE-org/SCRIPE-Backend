using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// TenantFeatureOverride repository interface.
/// </summary>
public interface IFeatureOverrideRepository : IRepository<TenantFeatureOverride, Guid>
{
    /// <summary>Get all overrides for a specific tenant.</summary>
    Task<IReadOnlyList<TenantFeatureOverride>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get a specific override for a tenant + feature combination.</summary>
    Task<TenantFeatureOverride?> GetByTenantAndFeatureAsync(
        Guid tenantId,
        Guid featureId,
        CancellationToken ct = default
    );
}

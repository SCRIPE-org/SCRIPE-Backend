using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for managing tenant-specific payment gateway configurations.
/// </summary>
public interface ITenantPaymentGatewayRepository
{
    /// <summary>Gets all gateway configurations for a tenant.</summary>
    Task<List<TenantPaymentGateway>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a gateway configuration by its own ID, regardless of gateway type.
    /// Used for cross-module existence checks (e.g. Custom Fields' entity-existence
    /// registry) -- this interface has no generic IRepository&lt;TEntity, TId&gt; base
    /// to inherit GetByIdAsync from, so it is declared explicitly here instead.
    /// </summary>
    Task<TenantPaymentGateway?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gets a specific gateway configuration for a tenant.</summary>
    Task<TenantPaymentGateway?> GetByTenantAndGatewayAsync(
        Guid tenantId,
        PaymentGatewayType gateway,
        CancellationToken ct = default
    );

    /// <summary>Gets the default gateway configuration for a tenant.</summary>
    Task<TenantPaymentGateway?> GetDefaultForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Adds a new gateway configuration.</summary>
    Task AddAsync(TenantPaymentGateway entity, CancellationToken ct = default);

    /// <summary>Updates an existing gateway configuration.</summary>
    void Update(TenantPaymentGateway entity);

    /// <summary>Deletes a gateway configuration.</summary>
    void Delete(TenantPaymentGateway entity);
}

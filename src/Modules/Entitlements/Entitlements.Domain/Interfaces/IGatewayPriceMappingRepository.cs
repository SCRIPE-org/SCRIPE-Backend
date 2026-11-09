using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for GatewayPriceMapping — caches gateway-specific product/plan IDs
/// per EditionPrice to prevent duplicate resource creation on each checkout.
/// </summary>
public interface IGatewayPriceMappingRepository
{
    Task<GatewayPriceMapping?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get an active mapping for a specific EditionPrice + Gateway combination.
    /// Returns null if no active mapping exists (caller must create and cache).
    /// </summary>
    Task<GatewayPriceMapping?> GetActiveAsync(
        Guid editionPriceId,
        PaymentGatewayType gateway,
        CancellationToken ct = default
    );

    /// <summary>Get all active mappings for a gateway (for admin/audit view).</summary>
    Task<IReadOnlyList<GatewayPriceMapping>> GetAllByGatewayAsync(
        PaymentGatewayType gateway,
        CancellationToken ct = default
    );

    Task AddAsync(GatewayPriceMapping mapping, CancellationToken ct = default);
    void Update(GatewayPriceMapping mapping);

    /// <summary>Deactivate all mappings for a given EditionPrice (called when price is archived).</summary>
    Task DeactivateByEditionPriceAsync(Guid editionPriceId, CancellationToken ct = default);
}

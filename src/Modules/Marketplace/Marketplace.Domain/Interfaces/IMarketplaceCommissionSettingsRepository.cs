using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>Repository for reading and updating the singleton MarketplaceCommissionSettings.</summary>
/// <summary>
/// Represents the IMarketplaceCommissionSettingsRepository type.
/// </summary>
public interface IMarketplaceCommissionSettingsRepository
{
    /// <summary>
    /// Get the singleton settings record.
    /// Returns null only if the DB has never been seeded (should self-heal).
    /// </summary>
    Task<MarketplaceCommissionSettings?> GetAsync(CancellationToken ct = default);

    /// <summary>Mark the settings record as modified (EF tracks it).</summary>
    void Update(MarketplaceCommissionSettings settings);

    /// <summary>Add the singleton if it was somehow deleted (self-heal).</summary>
    Task AddAsync(MarketplaceCommissionSettings settings, CancellationToken ct = default);
}

using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for the singleton MarketplaceCommissionSettings record.
/// Thread-safe: EF tracks the single instance per request scope.
/// </summary>
public sealed class MarketplaceCommissionSettingsRepository
    : IMarketplaceCommissionSettingsRepository
{
    private readonly MarketplaceDbContext _context;

    public MarketplaceCommissionSettingsRepository(MarketplaceDbContext context)
    {
        _context = context;
    }

    public Task<MarketplaceCommissionSettings?> GetAsync(CancellationToken ct = default) =>
        _context.MarketplaceCommissionSettings.FirstOrDefaultAsync(ct);

    public void Update(MarketplaceCommissionSettings settings) =>
        _context.MarketplaceCommissionSettings.Update(settings);

    public async Task AddAsync(
        MarketplaceCommissionSettings settings,
        CancellationToken ct = default
    ) => await _context.MarketplaceCommissionSettings.AddAsync(settings, ct);
}

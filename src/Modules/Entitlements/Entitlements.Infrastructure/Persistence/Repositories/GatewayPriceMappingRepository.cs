using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Gateway Price Mapping Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class GatewayPriceMappingRepository : IGatewayPriceMappingRepository
{
    private readonly EntitlementsDbContext _db;

    public GatewayPriceMappingRepository(EntitlementsDbContext db) => _db = db;

    public Task<GatewayPriceMapping?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.GatewayPriceMappings.FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, ct);

    public Task<GatewayPriceMapping?> GetActiveAsync(
        Guid editionPriceId,
        PaymentGatewayType gateway,
        CancellationToken ct = default
    ) =>
        _db
            .GatewayPriceMappings.AsNoTracking()
            .FirstOrDefaultAsync(
                m =>
                    m.EditionPriceId == editionPriceId
                    && m.Gateway == gateway
                    && m.IsActive
                    && !m.IsDeleted,
                ct
            );

    public async Task<IReadOnlyList<GatewayPriceMapping>> GetAllByGatewayAsync(
        PaymentGatewayType gateway,
        CancellationToken ct = default
    ) =>
        await _db
            .GatewayPriceMappings.AsNoTracking()
            .Where(m => m.Gateway == gateway && !m.IsDeleted)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(GatewayPriceMapping mapping, CancellationToken ct = default) =>
        await _db.GatewayPriceMappings.AddAsync(mapping, ct);

    public void Update(GatewayPriceMapping mapping) => _db.GatewayPriceMappings.Update(mapping);

    public async Task DeactivateByEditionPriceAsync(
        Guid editionPriceId,
        CancellationToken ct = default
    ) =>
        await _db
            .GatewayPriceMappings.Where(m => m.EditionPriceId == editionPriceId && m.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsActive, false), ct);
}

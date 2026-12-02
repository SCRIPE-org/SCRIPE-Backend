using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Payment Gateway Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantPaymentGatewayRepository : ITenantPaymentGatewayRepository
{
    private readonly EntitlementsDbContext _dbContext;

    public TenantPaymentGatewayRepository(EntitlementsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<TenantPaymentGateway>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .Set<TenantPaymentGateway>()
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .ToListAsync(ct);
    }

    public async Task<TenantPaymentGateway?> GetByTenantAndGatewayAsync(
        Guid tenantId,
        PaymentGatewayType gateway,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .Set<TenantPaymentGateway>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Gateway == gateway, ct);
    }

    public async Task<TenantPaymentGateway?> GetDefaultForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .Set<TenantPaymentGateway>()
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.IsEnabled)
            .OrderByDescending(x => x.IsDefault) // Prefer explicit default first
            .ThenByDescending(x => x.CreatedAt) // Then newest configured
            .FirstOrDefaultAsync(ct);
    }

    public async Task<TenantPaymentGateway?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext
            .Set<TenantPaymentGateway>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task AddAsync(TenantPaymentGateway entity, CancellationToken ct = default)
    {
        await _dbContext.Set<TenantPaymentGateway>().AddAsync(entity, ct);
    }

    public void Update(TenantPaymentGateway entity)
    {
        _dbContext.Set<TenantPaymentGateway>().Update(entity);
    }

    public void Delete(TenantPaymentGateway entity)
    {
        _dbContext.Set<TenantPaymentGateway>().Remove(entity);
    }
}

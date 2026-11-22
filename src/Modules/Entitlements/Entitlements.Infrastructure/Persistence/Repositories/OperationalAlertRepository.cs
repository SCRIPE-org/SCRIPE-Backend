using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for <see cref="OperationalAlert"/> — dead-letter table for ops review.
/// </summary>
public class OperationalAlertRepository : IOperationalAlertRepository
{
    private readonly EntitlementsDbContext _db;

    public OperationalAlertRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(OperationalAlert alert, CancellationToken ct = default)
    {
        await _db.OperationalAlerts.AddAsync(alert, ct);
    }

    public async Task<OperationalAlert?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.OperationalAlerts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<(IReadOnlyList<OperationalAlert> Items, int TotalCount)> GetOpenAsync(
        int page,
        int pageSize,
        string? typeFilter,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var query = _db
            .OperationalAlerts.AsNoTracking()
            .Where(a => a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged);

        if (!string.IsNullOrWhiteSpace(typeFilter))
            query = query.Where(a => a.Type == typeFilter);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task UpdateAsync(OperationalAlert alert, CancellationToken ct = default)
    {
        _db.OperationalAlerts.Update(alert);
    }
}

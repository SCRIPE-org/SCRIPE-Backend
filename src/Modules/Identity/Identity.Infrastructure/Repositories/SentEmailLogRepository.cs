using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Specifications;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of ISentEmailLogRepository.
/// </summary>
public sealed class SentEmailLogRepository : ISentEmailLogRepository
{
    private readonly IdentityDbContext _db;

    public SentEmailLogRepository(IdentityDbContext db) => _db = db;

    public async Task AddAsync(SentEmailLog log, CancellationToken ct = default) =>
        await _db.SentEmailLogs.AddAsync(log, ct);

    public async Task<(IReadOnlyList<SentEmailLog> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _db.SentEmailLogs.Where(new NotDeletedSpec<SentEmailLog>());

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task UpdateAsync(SentEmailLog log, CancellationToken ct = default)
    {
        _db.SentEmailLogs.Update(log);
        return Task.CompletedTask;
    }

    public async Task<SentEmailLog?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.SentEmailLogs.FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted, ct);

    public Task DeleteAsync(SentEmailLog log, CancellationToken ct = default)
    {
        log.IsDeleted = true;
        _db.SentEmailLogs.Update(log);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<SentEmailLog>> GetPendingEmailsDueAsync(
        DateTime now,
        int batchSize,
        CancellationToken ct = default
    )
    {
        return await _db
            .SentEmailLogs.Where(l =>
                !l.IsDeleted && l.Status == EmailDeliveryStatus.Pending && l.ScheduledAt <= now
            )
            .OrderBy(l => l.ScheduledAt)
            .Take(batchSize)
            .ToListAsync(ct);
    }
}

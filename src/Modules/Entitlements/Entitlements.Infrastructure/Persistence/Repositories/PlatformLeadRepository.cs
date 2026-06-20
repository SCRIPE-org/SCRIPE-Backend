using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for <see cref="PlatformLead"/> — contact-sales CRM records.
/// </summary>
public class PlatformLeadRepository : IPlatformLeadRepository
{
    private readonly EntitlementsDbContext _db;

    public PlatformLeadRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(PlatformLead lead, CancellationToken ct = default)
    {
        await _db.PlatformLeads.AddAsync(lead, ct);
    }

    public async Task<PlatformLead?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.PlatformLeads
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<PlatformLead?> FindDuplicateAsync(
        string email,
        string companyName,
        int withinHours = 168,
        CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.AddHours(-withinHours);
        return await _db.PlatformLeads
            .AsNoTracking()
            .Where(l =>
                l.Email == email &&
                l.CompanyName == companyName &&
                l.RequestedAt >= since)
            .OrderByDescending(l => l.RequestedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<int> CountTodayAsync(CancellationToken ct = default)
    {
        var utcMidnight = DateTime.UtcNow.Date;
        return await _db.PlatformLeads
            .AsNoTracking()
            .CountAsync(l => l.RequestedAt >= utcMidnight, ct);
    }

    public async Task<(IReadOnlyList<PlatformLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        LeadStatus? statusFilter,
        string? search,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);

        var query = _db.PlatformLeads.AsNoTracking();

        if (statusFilter.HasValue)
            query = query.Where(l => l.Status == statusFilter.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.Email.Contains(s) ||
                l.CompanyName.Contains(s) ||
                l.ContactName.Contains(s));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.RequestedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task UpdateAsync(PlatformLead lead, CancellationToken ct = default)
    {
        _db.PlatformLeads.Update(lead);
        await Task.CompletedTask;
    }

    public async Task<PlatformLead?> FindActiveLeadByCompanyAsync(string companyName, CancellationToken ct = default)
    {
        return await _db.PlatformLeads
            .AsNoTracking()
            .Where(l =>
                l.CompanyName == companyName &&
                l.Status != LeadStatus.Closed &&
                l.Status != LeadStatus.Converted)
            .OrderByDescending(l => l.RequestedAt)
            .FirstOrDefaultAsync(ct);
    }
}

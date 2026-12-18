using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmLeadRepository.
/// </summary>
public partial class CrmLeadRepository : Repository<CrmLead, Guid>, ICrmLeadRepository
{
    private readonly CRMDbContext _context;

    public CrmLeadRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public Task<(IReadOnlyList<CrmLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmLead, bool>>? visibilityFilter = null,
        string? search = null,
        LeadStatus? status = null,
        bool includeEmailInSearch = true,
        bool includePhoneInSearch = true,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            status,
            includeEmailInSearch,
            includePhoneInSearch,
            null,
            null,
            ct
        );

    public async Task<(IReadOnlyList<CrmLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmLead, bool>>? visibilityFilter,
        string? search,
        LeadStatus? status,
        bool includeEmailInSearch,
        bool includePhoneInSearch,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmLead>());

        // Apply D4/B Row-Level Visibility filter
        if (visibilityFilter != null)
        {
            query = query.Where(visibilityFilter);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                (x.Title != null && x.Title.ToLower().Contains(term))
                || (x.FirstName != null && x.FirstName.ToLower().Contains(term))
                || (x.LastName != null && x.LastName.ToLower().Contains(term))
                || (x.CompanyName != null && x.CompanyName.ToLower().Contains(term))
                || (includeEmailInSearch && x.Email != null && x.Email.ToLower().Contains(term))
                || (includePhoneInSearch && x.Phone != null && x.Phone.ToLower().Contains(term))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var descending = CrmSortDirectionHelper.IsDescending(sortDirection);
        query = CrmSortDirectionHelper.NormalizeKey(sortBy) switch
        {
            "title" => descending
                ? query.OrderByDescending(x => x.Title).ThenBy(x => x.Id)
                : query.OrderBy(x => x.Title).ThenBy(x => x.Id),
            "fullname" => descending
                ? query
                    .OrderByDescending(x => x.FirstName)
                    .ThenByDescending(x => x.LastName)
                    .ThenBy(x => x.Id)
                : query.OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id),
            "companyname" => descending
                ? query.OrderByDescending(x => x.CompanyName).ThenBy(x => x.Id)
                : query.OrderBy(x => x.CompanyName).ThenBy(x => x.Id),
            "status" => descending
                ? query.OrderByDescending(x => x.Status).ThenBy(x => x.Id)
                : query.OrderBy(x => x.Status).ThenBy(x => x.Id),
            "estimatedvalue" => descending
                ? query.OrderByDescending(x => x.EstimatedValue).ThenBy(x => x.Id)
                : query.OrderBy(x => x.EstimatedValue).ThenBy(x => x.Id),
            "source" => descending
                ? query.OrderByDescending(x => x.Source).ThenBy(x => x.Id)
                : query.OrderBy(x => x.Source).ThenBy(x => x.Id),
            "createdat" => descending
                ? query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : query.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<CrmLead?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default)
    {
        return await _context
            .Leads.Where(new NotDeletedSpec<CrmLead>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<bool> ExistsByEmailAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var normalizedEmail = email.Trim().ToLower();
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<CrmLead>())
            .Where(x => x.Email != null && x.Email.ToLower() == normalizedEmail);

        if (excludeId.HasValue)
        {
            query = query.Where(x => x.Id != excludeId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<CrmLead?> FindActiveLeadByCompanyOrEmailAsync(
        string company,
        string email,
        CancellationToken ct = default
    )
    {
        var normalizedEmail = email.Trim().ToLower();
        var normalizedCompany = company.Trim().ToLower();

        return await _context
            .Leads.AsNoTracking()
            .Where(new NotDeletedSpec<CrmLead>())
            .Where(x => x.Status != LeadStatus.Converted && x.Status != LeadStatus.Disqualified)
            .Where(x =>
                (x.Email != null && x.Email.ToLower() == normalizedEmail)
                || (x.CompanyName != null && x.CompanyName.ToLower() == normalizedCompany)
            )
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<int> CountTodayAsync(CancellationToken ct = default)
    {
        var todayUtc = DateTime.UtcNow.Date;
        return await _context
            .Leads.AsNoTracking()
            .Where(new NotDeletedSpec<CrmLead>())
            .Where(x => x.CreatedAt >= todayUtc)
            .CountAsync(ct);
    }

    public async Task<CrmLeadFunnelAggregate?> GetScopedFunnelAggregateAsync(
        Expression<Func<CrmLead, bool>> visibilityFilter,
        CancellationToken ct = default
    )
    {
        var grouped = await _context
            .Leads.AsNoTracking()
            .Where(new NotDeletedSpec<CrmLead>())
            .Where(visibilityFilter)
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var counts = grouped.ToDictionary(g => g.Status, g => g.Count);
        var newCount = counts.GetValueOrDefault(LeadStatus.New);
        var workingCount = counts.GetValueOrDefault(LeadStatus.Working);
        var qualifiedCount = counts.GetValueOrDefault(LeadStatus.Qualified);
        var convertedCount = counts.GetValueOrDefault(LeadStatus.Converted);
        var disqualifiedCount = counts.GetValueOrDefault(LeadStatus.Disqualified);
        var total = newCount + workingCount + qualifiedCount + convertedCount + disqualifiedCount;

        return new CrmLeadFunnelAggregate(
            total,
            newCount,
            workingCount,
            qualifiedCount,
            convertedCount,
            disqualifiedCount
        );
    }

    public async Task<IReadOnlyDictionary<Guid, CrmLead>?> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
            return new Dictionary<Guid, CrmLead>();

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, CrmLead>();

        var result = new Dictionary<Guid, CrmLead>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .Leads.AsNoTracking()
                .Where(new NotDeletedSpec<CrmLead>())
                .Where(x => batch.Contains(x.Id))
                .ToListAsync(ct);

            foreach (var row in chunkRows)
                result.TryAdd(row.Id, row);
        }

        return result;
    }
}

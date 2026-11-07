using CRM.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ICrmSalesActivityRepository"/>.
/// </summary>
public class CrmSalesActivityRepository
    : Repository<CrmSalesActivity, Guid>,
        ICrmSalesActivityRepository
{
    private readonly CRMDbContext _crmContext;

    public CrmSalesActivityRepository(CRMDbContext context)
        : base(context)
    {
        _crmContext = context;
    }

    public async Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId = null,
        Guid? accountId = null,
        Guid? opportunityId = null,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(a => !a.IsDeleted);

        if (leadId.HasValue)
        {
            query = query.Where(a => a.LeadId == leadId.Value);
        }

        if (accountId.HasValue)
        {
            query = query.Where(a => a.AccountId == accountId.Value);
        }

        if (opportunityId.HasValue)
        {
            query = query.Where(a => a.OpportunityId == opportunityId.Value);
        }

        if (activityKind.HasValue)
        {
            query = query.Where(a => a.ActivityKind == activityKind.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.OccurredAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<CrmSalesActivity>> GetActivitiesByParentAsync(
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(a => !a.IsDeleted);

        if (leadId.HasValue)
        {
            query = query.Where(a => a.LeadId == leadId.Value);
        }

        if (accountId.HasValue)
        {
            query = query.Where(a => a.AccountId == accountId.Value);
        }

        if (opportunityId.HasValue)
        {
            query = query.Where(a => a.OpportunityId == opportunityId.Value);
        }

        return await query.OrderByDescending(a => a.OccurredAtUtc).Take(100).ToListAsync(ct);
    }
}

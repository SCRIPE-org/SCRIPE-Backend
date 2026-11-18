using System.Linq.Expressions;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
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

    public async Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> GetPagedVisibleActivitiesAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountPartyRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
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

        var visibleLeads = _crmContext.Leads.AsNoTracking().Where(leadVisibility);
        var visibleAccounts = _crmContext.AccountPartyRefs.AsNoTracking().Where(accountVisibility);
        var visibleOpps = _crmContext.Opportunities.AsNoTracking().Where(oppVisibility);

        var query = AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId == tenantId)
            .Where(a =>
                (a.LeadId.HasValue && visibleLeads.Any(l => l.Id == a.LeadId.Value))
                || (a.AccountId.HasValue && visibleAccounts.Any(acc => acc.Id == a.AccountId.Value))
                || (a.OpportunityId.HasValue && visibleOpps.Any(o => o.Id == a.OpportunityId.Value))
                || (
                    !a.LeadId.HasValue
                    && !a.AccountId.HasValue
                    && !a.OpportunityId.HasValue
                    && a.ActorUserId == callerUserId
                )
            );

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
}

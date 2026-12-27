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

    public Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId = null,
        Guid? accountId = null,
        Guid? opportunityId = null,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default
    ) =>
        GetPagedActivitiesAsync(
            page,
            pageSize,
            leadId,
            accountId,
            opportunityId,
            activityKind,
            null,
            null,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        SalesActivityKind? activityKind,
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

        query = ApplySorting(query, sortBy, sortDirection);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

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

    public Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> GetPagedVisibleActivitiesAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default
    ) =>
        GetPagedVisibleActivitiesAsync(
            page,
            pageSize,
            tenantId,
            callerUserId,
            leadVisibility,
            accountVisibility,
            oppVisibility,
            activityKind,
            null,
            null,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> GetPagedVisibleActivitiesAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        SalesActivityKind? activityKind,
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

        var visibleLeads = _crmContext.Leads.AsNoTracking().Where(leadVisibility);
        var visibleAccounts = _crmContext.AccountContactRefs.AsNoTracking().Where(accountVisibility);
        var visibleOpps = _crmContext.Opportunities.AsNoTracking().Where(oppVisibility);

        var query = AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId == tenantId)
            .Where(a =>
                (
                    a.LeadId.HasValue
                    || a.AccountId.HasValue
                    || a.OpportunityId.HasValue
                    || a.ActorUserId == callerUserId
                )
                && (!a.LeadId.HasValue || visibleLeads.Any(l => l.Id == a.LeadId.Value))
                && (
                    !a.AccountId.HasValue || visibleAccounts.Any(acc => acc.Id == a.AccountId.Value)
                )
                && (
                    !a.OpportunityId.HasValue || visibleOpps.Any(o => o.Id == a.OpportunityId.Value)
                )
            );

        if (activityKind.HasValue)
        {
            query = query.Where(a => a.ActivityKind == activityKind.Value);
        }

        var totalCount = await query.CountAsync(ct);

        query = ApplySorting(query, sortBy, sortDirection);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    private static IQueryable<CrmSalesActivity> ApplySorting(
        IQueryable<CrmSalesActivity> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = CrmSortDirectionHelper.IsDescending(sortDirection);
        return CrmSortDirectionHelper.NormalizeKey(sortBy) switch
        {
            "summary" => descending
                ? query.OrderByDescending(a => a.Summary).ThenBy(a => a.Id)
                : query.OrderBy(a => a.Summary).ThenBy(a => a.Id),
            "activitykind" => descending
                ? query.OrderByDescending(a => a.ActivityKind).ThenBy(a => a.Id)
                : query.OrderBy(a => a.ActivityKind).ThenBy(a => a.Id),
            "actordisplaysnapshot" => descending
                ? query.OrderByDescending(a => a.ActorDisplaySnapshot).ThenBy(a => a.Id)
                : query.OrderBy(a => a.ActorDisplaySnapshot).ThenBy(a => a.Id),
            "occurredatutc" or "createdat" => descending
                ? query.OrderByDescending(a => a.OccurredAtUtc).ThenBy(a => a.Id)
                : query.OrderBy(a => a.OccurredAtUtc).ThenBy(a => a.Id),
            _ => query.OrderByDescending(a => a.OccurredAtUtc).ThenBy(a => a.Id),
        };
    }

    public async Task<CrmActivitySummaryAggregate?> GetScopedActivitySummaryAggregateAsync(
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        CancellationToken ct = default
    )
    {
        var visibleLeads = _crmContext.Leads.AsNoTracking().Where(leadVisibility);
        var visibleAccounts = _crmContext.AccountContactRefs.AsNoTracking().Where(accountVisibility);
        var visibleOpps = _crmContext.Opportunities.AsNoTracking().Where(oppVisibility);

        var grouped = await AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId == tenantId)
            .Where(a =>
                (
                    a.LeadId.HasValue
                    || a.AccountId.HasValue
                    || a.OpportunityId.HasValue
                    || a.ActorUserId == callerUserId
                )
                && (!a.LeadId.HasValue || visibleLeads.Any(l => l.Id == a.LeadId.Value))
                && (
                    !a.AccountId.HasValue || visibleAccounts.Any(acc => acc.Id == a.AccountId.Value)
                )
                && (
                    !a.OpportunityId.HasValue || visibleOpps.Any(o => o.Id == a.OpportunityId.Value)
                )
            )
            .GroupBy(a => new
            {
                a.ActivityKind,
                HasComm = a.CommunicationRefId.HasValue,
                HasWork = a.WorkItemRefId.HasValue,
            })
            .Select(g => new
            {
                g.Key.ActivityKind,
                g.Key.HasComm,
                g.Key.HasWork,
                Count = g.Count(),
            })
            .ToListAsync(ct);

        var total = grouped.Sum(g => g.Count);
        var notes = grouped.Where(g => g.ActivityKind == SalesActivityKind.Note).Sum(g => g.Count);
        var calls = grouped
            .Where(g => g.ActivityKind == SalesActivityKind.CallLog)
            .Sum(g => g.Count);
        var meetings = grouped
            .Where(g => g.ActivityKind == SalesActivityKind.MeetingLog)
            .Sum(g => g.Count);
        var comms = grouped
            .Where(g => g.ActivityKind == SalesActivityKind.CommunicationSent || g.HasComm)
            .Sum(g => g.Count);
        var followUps = grouped
            .Where(g => g.ActivityKind == SalesActivityKind.FollowUpLinked || g.HasWork)
            .Sum(g => g.Count);

        return new CrmActivitySummaryAggregate(total, notes, calls, meetings, comms, followUps);
    }
}

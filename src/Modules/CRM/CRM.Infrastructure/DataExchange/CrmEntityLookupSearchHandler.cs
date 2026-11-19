using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Search dispatcher for <see cref="CrmEntityLookupProvider"/> enforcing FLS and tenant scope.
/// </summary>
internal static partial class CrmEntityLookupSearchHandler
{
    public static async Task<PagedResult<EntityLookupRow>> SearchAsync(
        CRMDbContext db,
        ICrmPartyReadService partyReadService,
        IRestrictedFieldsResolver restrictedFields,
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<EntityLookupRow>.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var tenantIds = scope.TenantIds;

        return request.EntityTypeKey.ToLowerInvariant() switch
        {
            "crm.lead" => await SearchLeadsAsync(
                db,
                restrictedFields,
                search,
                tenantIds,
                page,
                pageSize,
                ct
            ),
            "crm.opportunity" => await SearchOpportunitiesAsync(
                db,
                restrictedFields,
                search,
                tenantIds,
                page,
                pageSize,
                ct
            ),
            "crm.account" => await SearchAccountsAsync(
                db,
                partyReadService,
                restrictedFields,
                search,
                tenantIds,
                page,
                pageSize,
                ct
            ),
            "crm.contact" => await SearchContactsAsync(
                db,
                partyReadService,
                restrictedFields,
                search,
                tenantIds,
                page,
                pageSize,
                ct
            ),
            "crm.activity" => await SearchActivitiesAsync(
                db,
                search,
                tenantIds,
                page,
                pageSize,
                ct
            ),
            _ => PagedResult<EntityLookupRow>.Empty(page, pageSize),
        };
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchLeadsAsync(
        CRMDbContext db,
        IRestrictedFieldsResolver restrictedFields,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.leads", ct);
        if (fls.Contains("Title", StringComparer.OrdinalIgnoreCase))
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        var canSearchEmail = !fls.Contains("Email", StringComparer.OrdinalIgnoreCase);
        var canSearchCompany = !fls.Contains("CompanyName", StringComparer.OrdinalIgnoreCase);

        var q = db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
        if (tenantIds is not null)
            q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null)
        {
            q = (canSearchEmail, canSearchCompany) switch
            {
                (true, true) => q.Where(x =>
                    (x.Title != null && x.Title.Contains(search))
                    || (x.Email != null && x.Email.Contains(search))
                    || (x.CompanyName != null && x.CompanyName.Contains(search))
                ),
                (true, false) => q.Where(x =>
                    (x.Title != null && x.Title.Contains(search))
                    || (x.Email != null && x.Email.Contains(search))
                ),
                (false, true) => q.Where(x =>
                    (x.Title != null && x.Title.Contains(search))
                    || (x.CompanyName != null && x.CompanyName.Contains(search))
                ),
                (false, false) => q.Where(x => x.Title != null && x.Title.Contains(search)),
            };
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(
                    x.Id,
                    x.Title
                        ?? (canSearchCompany ? x.CompanyName : null)
                        ?? (canSearchEmail ? x.Email : null)
                        ?? x.Id.ToString(),
                    canSearchCompany ? x.CompanyName : null,
                    x.Status != Domain.Enums.LeadStatus.Disqualified
                ),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchOpportunitiesAsync(
        CRMDbContext db,
        IRestrictedFieldsResolver restrictedFields,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.opportunities", ct);
        if (fls.Contains("Title"))
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        var q = db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
        if (tenantIds is not null)
            q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null)
            q = q.Where(x => x.Title.Contains(search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(
                    x.Id,
                    x.Title,
                    x.StageLabelEnSnapshot,
                    x.Status == Domain.Enums.OpportunityStatus.Open
                ),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchActivitiesAsync(
        CRMDbContext db,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var q = db.SalesActivities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
        if (tenantIds is not null)
            q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null)
            q = q.Where(x => x.Summary.Contains(search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.OccurredAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(x.Id, x.Summary, x.ActivityKind.ToString(), x.IsActive),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }
}

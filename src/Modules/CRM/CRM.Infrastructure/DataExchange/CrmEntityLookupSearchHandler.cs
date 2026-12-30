using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Search dispatcher for <see cref="CrmEntityLookupProvider"/> enforcing FLS, D4/B record visibility, and tenant scope.
/// </summary>
internal static partial class CrmEntityLookupSearchHandler
{
    public static async Task<PagedResult<EntityLookupRow>> SearchAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<EntityLookupRow>.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();

        return request.EntityTypeKey.ToLowerInvariant() switch
        {
            "crm.lead" => await SearchLeadsAsync(
                db,
                restrictedFields,
                currentUser,
                visibilityPolicy,
                search,
                scope,
                page,
                pageSize,
                ct
            ),
            "crm.opportunity" => await SearchOpportunitiesAsync(
                db,
                restrictedFields,
                currentUser,
                visibilityPolicy,
                search,
                scope,
                page,
                pageSize,
                ct
            ),
            "crm.account" => await SearchAccountsAsync(
                db,
                contactReadService,
                restrictedFields,
                currentUser,
                visibilityPolicy,
                search,
                scope,
                page,
                pageSize,
                ct
            ),
            "crm.contact" => await SearchContactsAsync(
                db,
                contactReadService,
                restrictedFields,
                currentUser,
                visibilityPolicy,
                search,
                scope,
                page,
                pageSize,
                ct
            ),
            "crm.activity" => await SearchActivitiesAsync(
                db,
                restrictedFields,
                currentUser,
                visibilityPolicy,
                search,
                scope,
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
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        string? search,
        EntityLookupScope scope,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.leads", ct),
            CrmDataExchangeSecurityHelper.LeadAliases
        );
        if (fls.Contains("Title"))
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        var canSearchEmail = !fls.Contains("Email");
        var canSearchCompany = !fls.Contains("CompanyName");

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Lead,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);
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
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        string? search,
        EntityLookupScope scope,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.opportunities", ct),
            CrmDataExchangeSecurityHelper.OpportunityAliases
        );
        if (fls.Contains("Title"))
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        var canShowStage = !fls.Contains("StageKey") && !fls.Contains("StageLabelEnSnapshot");
        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Opportunity,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);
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
                    canShowStage ? x.StageLabelEnSnapshot : null,
                    x.Status == Domain.Enums.OpportunityStatus.Open
                ),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchActivitiesAsync(
        CRMDbContext db,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        string? search,
        EntityLookupScope scope,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.activities", ct),
            CrmExportVisibilityHelper.ActivityAliases
        );
        if (fls.Contains("Summary"))
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        var canShowKind = !fls.Contains("Kind");
        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupActivityVisibilityAsync(
            db,
            db.SalesActivities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);
        if (search is not null)
            q = q.Where(x => x.Summary.Contains(search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.OccurredAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(
                    x.Id,
                    x.Summary,
                    canShowKind ? x.ActivityKind.ToString() : null,
                    x.IsActive
                ),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }
}

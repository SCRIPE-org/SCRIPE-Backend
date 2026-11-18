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
internal static class CrmEntityLookupSearchHandler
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
            "crm.lead" => await SearchLeadsAsync(db, restrictedFields, search, tenantIds, page, pageSize, ct),
            "crm.opportunity" => await SearchOpportunitiesAsync(db, restrictedFields, search, tenantIds, page, pageSize, ct),
            "crm.account" => await SearchAccountsAsync(db, partyReadService, restrictedFields, search, tenantIds, page, pageSize, ct),
            "crm.contact" => await SearchContactsAsync(db, partyReadService, restrictedFields, search, tenantIds, page, pageSize, ct),
            "crm.activity" => await SearchActivitiesAsync(db, search, tenantIds, page, pageSize, ct),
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
        if (tenantIds is not null) q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null)
        {
            q = (canSearchEmail, canSearchCompany) switch
            {
                (true, true) => q.Where(x => (x.Title != null && x.Title.Contains(search)) || (x.Email != null && x.Email.Contains(search)) || (x.CompanyName != null && x.CompanyName.Contains(search))),
                (true, false) => q.Where(x => (x.Title != null && x.Title.Contains(search)) || (x.Email != null && x.Email.Contains(search))),
                (false, true) => q.Where(x => (x.Title != null && x.Title.Contains(search)) || (x.CompanyName != null && x.CompanyName.Contains(search))),
                (false, false) => q.Where(x => x.Title != null && x.Title.Contains(search)),
            };
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(
                    x.Id,
                    x.Title ?? (canSearchCompany ? x.CompanyName : null) ?? (canSearchEmail ? x.Email : null) ?? x.Id.ToString(),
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
        if (tenantIds is not null) q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null) q = q.Where(x => x.Title.Contains(search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new EntityLookupRow(
                new EntityLookupItem(x.Id, x.Title, x.StageLabelEnSnapshot, x.Status == Domain.Enums.OpportunityStatus.Open),
                x.TenantId
            ))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchAccountsAsync(
        CRMDbContext db,
        ICrmPartyReadService partyReadService,
        IRestrictedFieldsResolver restrictedFields,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.accounts", ct);
        var canSearchName = !fls.Contains("OrganizationNameEn") && !fls.Contains("OrganizationNameAr");
        var canSearchEmail = !fls.Contains("Email");
        var canSearchPhone = !fls.Contains("Phone");
        var canSearchTier = !fls.Contains("CommercialTierCode");

        var q = db.AccountPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
        if (tenantIds is not null) q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

        if (search is not null)
        {
            if (!canSearchName && !canSearchEmail && !canSearchPhone && !canSearchTier)
                return PagedResult<EntityLookupRow>.Empty(page, pageSize);

            IReadOnlyList<Guid>? partyIds = null;
            if (canSearchName || canSearchEmail || canSearchPhone)
            {
                partyIds = await partyReadService.SearchPartyIdsAsync(
                    search, "Organization", canSearchName, canSearchEmail, canSearchPhone, 2000, ct
                );
                if (partyIds is null && canSearchName)
                {
                    var candidates = await partyReadService.FindCandidatePartiesAsync(search, CrmPartyReadPurpose.AccountDirectoryAndDetail, ct);
                    partyIds = candidates.Select(c => c.PartyId).ToList();
                }
            }

            var idList = partyIds ?? Array.Empty<Guid>();
            q = q.Where(x => idList.Contains(x.PartyId) || (canSearchTier && x.CommercialTierCode != null && x.CommercialTierCode.Contains(search)));
        }

        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var summaries = await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(partyReadService, raw.Select(a => a.PartyId), ct);

        var rows = new List<EntityLookupRow>(raw.Count);
        foreach (var acc in raw)
        {
            summaries.TryGetValue(acc.PartyId, out var summary);
            var label = canSearchName ? (summary?.LegalNameEn ?? (canSearchTier ? acc.CommercialTierCode : null) ?? acc.Id.ToString()) : acc.Id.ToString();
            rows.Add(new EntityLookupRow(new EntityLookupItem(acc.Id, label, canSearchTier ? acc.CommercialTierCode : null, summary?.IsActive ?? true), acc.TenantId));
        }
        return new PagedResult<EntityLookupRow>(rows, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchContactsAsync(
        CRMDbContext db,
        ICrmPartyReadService partyReadService,
        IRestrictedFieldsResolver restrictedFields,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.contacts", ct);
        var canSearchName = !fls.Contains("FullNameEn") && !fls.Contains("FullNameAr");
        var canSearchEmail = !fls.Contains("Email");
        var canSearchPhone = !fls.Contains("Phone");
        var canSearchJobTitle = !fls.Contains("JobTitleSnapshot");

        var q = db.ContactPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
        if (tenantIds is not null) q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

        if (search is not null)
        {
            if (!canSearchName && !canSearchEmail && !canSearchPhone && !canSearchJobTitle)
                return PagedResult<EntityLookupRow>.Empty(page, pageSize);

            IReadOnlyList<Guid>? partyIds = null;
            if (canSearchName || canSearchEmail || canSearchPhone)
            {
                partyIds = await partyReadService.SearchPartyIdsAsync(
                    search, "Person", canSearchName, canSearchEmail, canSearchPhone, 2000, ct
                );
                if (partyIds is null && canSearchName)
                {
                    var candidates = await partyReadService.FindCandidatePartiesAsync(search, CrmPartyReadPurpose.ContactDirectoryAndDetail, ct);
                    partyIds = candidates.Select(c => c.PartyId).ToList();
                }
            }

            var idList = partyIds ?? Array.Empty<Guid>();
            q = q.Where(x => idList.Contains(x.PersonPartyId) || (canSearchJobTitle && x.JobTitleSnapshot != null && x.JobTitleSnapshot.Contains(search)));
        }

        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var summaries = await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(partyReadService, raw.Select(c => c.PersonPartyId), ct);

        var rows = new List<EntityLookupRow>(raw.Count);
        foreach (var contact in raw)
        {
            summaries.TryGetValue(contact.PersonPartyId, out var summary);
            var label = canSearchName ? (summary?.LegalNameEn ?? (canSearchJobTitle ? contact.JobTitleSnapshot : null) ?? contact.Id.ToString()) : contact.Id.ToString();
            rows.Add(new EntityLookupRow(new EntityLookupItem(contact.Id, label, canSearchJobTitle ? contact.JobTitleSnapshot : null, summary?.IsActive ?? true), contact.TenantId));
        }
        return new PagedResult<EntityLookupRow>(rows, total, page, pageSize);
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
        if (tenantIds is not null) q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
        if (search is not null) q = q.Where(x => x.Summary.Contains(search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.OccurredAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new EntityLookupRow(new EntityLookupItem(x.Id, x.Summary, x.ActivityKind.ToString(), x.IsActive), x.TenantId))
            .ToListAsync(ct);
        return new PagedResult<EntityLookupRow>(items, total, page, pageSize);
    }
}

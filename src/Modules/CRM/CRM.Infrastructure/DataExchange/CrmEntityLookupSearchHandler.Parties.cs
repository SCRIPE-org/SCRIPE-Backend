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
/// Party-backed Account and Contact lookup search queries for <see cref="CrmEntityLookupSearchHandler"/>.
/// </summary>
internal static partial class CrmEntityLookupSearchHandler
{
    private static async Task<PagedResult<EntityLookupRow>> SearchAccountsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService partyReadService,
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
            await restrictedFields.GetRestrictedFieldsAsync("crm.accounts", ct),
            CrmDataExchangeSecurityHelper.AccountAliases
        );
        var canSearchName =
            !fls.Contains("OrganizationNameEn") && !fls.Contains("OrganizationNameAr");
        var canSearchEmail = !fls.Contains("Email");
        var canSearchPhone = !fls.Contains("Phone");
        var canSearchTier = !fls.Contains("CommercialTierCode");

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.AccountPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Account,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        if (search is not null)
        {
            if (!canSearchName && !canSearchEmail && !canSearchPhone && !canSearchTier)
                return PagedResult<EntityLookupRow>.Empty(page, pageSize);

            IReadOnlyList<Guid>? partyIds = null;
            if (canSearchName || canSearchEmail || canSearchPhone)
            {
                partyIds = await partyReadService.SearchContactIdsAsync(
                    search,
                    "Organization",
                    canSearchName,
                    canSearchEmail,
                    canSearchPhone,
                    2000,
                    ct
                );
                if (partyIds is null && canSearchName)
                {
                    var candidates = await partyReadService.FindCandidateContactsAsync(
                        search,
                        CrmContactDirectoryReadPurpose.AccountDirectoryAndDetail,
                        ct
                    );
                    partyIds = candidates.Select(c => c.ContactId).ToList();
                }
            }

            var idList = partyIds ?? Array.Empty<Guid>();
            q = q.Where(x =>
                idList.Contains(x.PartyId)
                || (
                    canSearchTier
                    && x.CommercialTierCode != null
                    && x.CommercialTierCode.Contains(search)
                )
            );
        }

        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var summaries = await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(
            partyReadService,
            raw.Select(a => a.PartyId),
            ct
        );

        var rows = new List<EntityLookupRow>(raw.Count);
        foreach (var acc in raw)
        {
            summaries.TryGetValue(acc.PartyId, out var summary);
            var label = canSearchName
                ? (
                    summary?.LegalNameEn
                    ?? (canSearchTier ? acc.CommercialTierCode : null)
                    ?? acc.Id.ToString()
                )
                : acc.Id.ToString();
            rows.Add(
                new EntityLookupRow(
                    new EntityLookupItem(
                        acc.Id,
                        label,
                        canSearchTier ? acc.CommercialTierCode : null,
                        summary?.IsActive ?? true
                    ),
                    acc.TenantId
                )
            );
        }
        return new PagedResult<EntityLookupRow>(rows, total, page, pageSize);
    }

    private static async Task<PagedResult<EntityLookupRow>> SearchContactsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService partyReadService,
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
            await restrictedFields.GetRestrictedFieldsAsync("crm.contacts", ct),
            CrmDataExchangeSecurityHelper.ContactAliases
        );
        var canSearchName = !fls.Contains("FullNameEn") && !fls.Contains("FullNameAr");
        var canSearchEmail = !fls.Contains("Email");
        var canSearchPhone = !fls.Contains("Phone");
        var canSearchJobTitle = !fls.Contains("JobTitleSnapshot");

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.ContactPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Contact,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return PagedResult<EntityLookupRow>.Empty(page, pageSize);

        if (search is not null)
        {
            if (!canSearchName && !canSearchEmail && !canSearchPhone && !canSearchJobTitle)
                return PagedResult<EntityLookupRow>.Empty(page, pageSize);

            IReadOnlyList<Guid>? partyIds = null;
            if (canSearchName || canSearchEmail || canSearchPhone)
            {
                partyIds = await partyReadService.SearchContactIdsAsync(
                    search,
                    "Person",
                    canSearchName,
                    canSearchEmail,
                    canSearchPhone,
                    2000,
                    ct
                );
                if (partyIds is null && canSearchName)
                {
                    var candidates = await partyReadService.FindCandidateContactsAsync(
                        search,
                        CrmContactDirectoryReadPurpose.ContactDirectoryAndDetail,
                        ct
                    );
                    partyIds = candidates.Select(c => c.ContactId).ToList();
                }
            }

            var idList = partyIds ?? Array.Empty<Guid>();
            q = q.Where(x =>
                idList.Contains(x.PersonPartyId)
                || (
                    canSearchJobTitle
                    && x.JobTitleSnapshot != null
                    && x.JobTitleSnapshot.Contains(search)
                )
            );
        }

        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var summaries = await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(
            partyReadService,
            raw.Select(c => c.PersonPartyId),
            ct
        );

        var rows = new List<EntityLookupRow>(raw.Count);
        foreach (var contact in raw)
        {
            summaries.TryGetValue(contact.PersonPartyId, out var summary);
            var label = canSearchName
                ? (
                    summary?.LegalNameEn
                    ?? (canSearchJobTitle ? contact.JobTitleSnapshot : null)
                    ?? contact.Id.ToString()
                )
                : contact.Id.ToString();
            rows.Add(
                new EntityLookupRow(
                    new EntityLookupItem(
                        contact.Id,
                        label,
                        canSearchJobTitle ? contact.JobTitleSnapshot : null,
                        summary?.IsActive ?? true
                    ),
                    contact.TenantId
                )
            );
        }
        return new PagedResult<EntityLookupRow>(rows, total, page, pageSize);
    }
}

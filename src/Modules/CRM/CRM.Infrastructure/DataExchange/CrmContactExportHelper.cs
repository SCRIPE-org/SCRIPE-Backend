using System.Runtime.CompilerServices;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Streaming export helper for <see cref="CrmContactDataExchangeProvider"/>.
/// </summary>
internal static partial class CrmContactExportHelper
{
    public static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        DataExchangeExportQuery query,
        ICurrentUser? currentUser = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        query = query with
        {
            RestrictedFields = CrmExportVisibilityHelper.ExpandRestrictedFields(
                query.RestrictedFields,
                CrmExportVisibilityHelper.ContactAliases
            ),
        };

        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var needle = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var canSearchNameEn = !query.RestrictedFields.Contains("FullNameEn");
        var canSearchNameAr = !query.RestrictedFields.Contains("FullNameAr");
        var canSearchName = canSearchNameEn || canSearchNameAr;
        var canSearchEmail = !query.RestrictedFields.Contains("Email");
        var canSearchPhone = !query.RestrictedFields.Contains("Phone");
        var canSearchAccount = !query.RestrictedFields.Contains("PrimaryAccount");
        var canSearchJobTitle = !query.RestrictedFields.Contains("JobTitleSnapshot");
        var canSearchDept = !query.RestrictedFields.Contains("DepartmentName");
        var canSearchNotes = !query.RestrictedFields.Contains("CommercialNotes");

        var scopedQuery = await CrmExportVisibilityHelper.TryApplyRecordVisibilityAsync(
            db.PersonContactRefs.AsNoTracking()
                .Where(x => !x.IsDeleted && x.TenantId == query.TenantId),
            query.TenantId,
            CrmGrantEntityType.Contact,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (scopedQuery is null)
            yield break;

        var baseQuery = scopedQuery;
        var useInMemoryFallbackSearch = false;

        if (needle is not null)
        {
            if (
                !canSearchName
                && !canSearchEmail
                && !canSearchPhone
                && !canSearchAccount
                && !canSearchJobTitle
                && !canSearchDept
                && !canSearchNotes
            )
                yield break;

            IReadOnlyList<Guid>? personContactMatches =
                (canSearchName || canSearchEmail || canSearchPhone)
                    ? await contactReadService.SearchContactIdsAsync(
                        needle,
                        "Person",
                        canSearchName,
                        canSearchEmail,
                        canSearchPhone,
                        5000,
                        ct
                    )
                    : null;

            var matchingAccountIds = new List<Guid>();
            if (canSearchAccount && personContactMatches is not null)
            {
                var accContactIds = await contactReadService.SearchContactIdsAsync(
                    needle,
                    "Organization",
                    true,
                    false,
                    false,
                    2000,
                    ct
                );
                if (accContactIds is { Count: > 0 })
                {
                    foreach (var chunk in accContactIds.Chunk(200))
                    {
                        matchingAccountIds.AddRange(
                            await db
                                .AccountContactRefs.AsNoTracking()
                                .Where(a =>
                                    !a.IsDeleted
                                    && a.TenantId == query.TenantId
                                    && chunk.Contains(a.CanonicalContactId)
                                )
                                .Select(a => a.Id)
                                .ToListAsync(ct)
                        );
                    }
                }
            }

            if (personContactMatches is not null)
            {
                if (
                    personContactMatches.Count == 0
                    && matchingAccountIds.Count == 0
                    && !canSearchJobTitle
                    && !canSearchDept
                    && !canSearchNotes
                )
                    yield break;

                baseQuery = baseQuery.Where(x =>
                    personContactMatches.Contains(x.PersonContactId)
                    || (
                        canSearchAccount
                        && x.PrimaryAccountId.HasValue
                        && matchingAccountIds.Contains(x.PrimaryAccountId.Value)
                    )
                    || (
                        canSearchJobTitle
                        && x.JobTitleSnapshot != null
                        && x.JobTitleSnapshot.Contains(needle)
                    )
                    || (
                        canSearchDept
                        && x.DepartmentName != null
                        && x.DepartmentName.Contains(needle)
                    )
                    || (
                        canSearchNotes
                        && x.CommercialNotes != null
                        && x.CommercialNotes.Contains(needle)
                    )
                );
            }
            else
            {
                useInMemoryFallbackSearch = true;
            }
        }

        var needSummary =
            useInMemoryFallbackSearch
            || selected is null
            || selected.Contains("FullNameEn")
            || selected.Contains("FullNameAr");
        var needContacts =
            useInMemoryFallbackSearch
            || selected is null
            || selected.Contains("Email")
            || selected.Contains("Phone");
        var needAccount =
            useInMemoryFallbackSearch || selected is null || selected.Contains("PrimaryAccount");

        var remaining = Math.Max(1, query.MaxRows);
        const int pageSize = 1000;
        DateTime? lastCreatedAt = null;
        Guid? lastId = null;

        while (remaining > 0)
        {
            var take = Math.Min(pageSize, remaining);
            var pageQuery = baseQuery;
            if (lastCreatedAt.HasValue && lastId.HasValue)
            {
                var cursorDate = lastCreatedAt.Value;
                var cursorId = lastId.Value;
                pageQuery = pageQuery.Where(x =>
                    x.CreatedAt < cursorDate
                    || (x.CreatedAt == cursorDate && x.Id.CompareTo(cursorId) > 0)
                );
            }

            var page = await pageQuery
                .OrderByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Take(take)
                .ToListAsync(ct);
            if (page.Count == 0)
                yield break;

            var personContactIds = page.Select(x => x.PersonContactId).Distinct().ToList();
            var summaries = needSummary
                ? await CrmDataExchangeHelpers.BatchResolveContactSummariesAsync(
                    contactReadService,
                    personContactIds,
                    ct
                )
                : new Dictionary<Guid, CrmContactMaskedSummaryDto>();
            var contacts = needContacts
                ? await CrmDataExchangeHelpers.BatchResolveContactPrimaryContactsAsync(
                    contactReadService,
                    personContactIds,
                    ct
                )
                : new Dictionary<Guid, (string? Email, string? Phone)>();
            var accountNames = needAccount
                ? await CrmDataExchangeHelpers.BatchResolveAccountNamesAsync(
                    db,
                    contactReadService,
                    query.TenantId,
                    page.Where(x => x.PrimaryAccountId.HasValue)
                        .Select(x => x.PrimaryAccountId!.Value),
                    ct
                )
                : new Dictionary<Guid, string>();

            foreach (var x in page)
            {
                if (remaining <= 0)
                    yield break;

                summaries.TryGetValue(x.PersonContactId, out var summary);
                contacts.TryGetValue(x.PersonContactId, out var contact);
                var email = contact.Email;
                var phone = contact.Phone;
                var accountName =
                    x.PrimaryAccountId.HasValue
                    && accountNames.TryGetValue(x.PrimaryAccountId.Value, out var accName)
                        ? accName
                        : null;

                if (
                    useInMemoryFallbackSearch
                    && needle is not null
                    && !MatchesInMemoryFallbackSearch(
                        x,
                        summary,
                        email,
                        phone,
                        accountName,
                        needle,
                        canSearchNameEn,
                        canSearchNameAr,
                        canSearchEmail,
                        canSearchPhone,
                        canSearchAccount,
                        canSearchJobTitle,
                        canSearchDept,
                        canSearchNotes
                    )
                )
                {
                    continue;
                }

                yield return BuildExportRow(
                    x,
                    summary,
                    email,
                    phone,
                    accountName,
                    selected,
                    query.RestrictedFields
                );
                remaining--;
            }

            if (page.Count < take)
                yield break;

            var last = page[^1];
            lastCreatedAt = last.CreatedAt;
            lastId = last.Id;
        }
    }
}

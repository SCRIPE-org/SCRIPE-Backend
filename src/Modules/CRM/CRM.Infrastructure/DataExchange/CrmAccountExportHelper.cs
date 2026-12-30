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
/// Streaming export helper for <see cref="CrmAccountDataExchangeProvider"/>.
/// </summary>
internal static class CrmAccountExportHelper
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
                CrmExportVisibilityHelper.AccountAliases
            ),
        };

        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var needle = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var canSearchOrgNameEn = !query.RestrictedFields.Contains("OrganizationNameEn");
        var canSearchOrgNameAr = !query.RestrictedFields.Contains("OrganizationNameAr");
        var canSearchOrgName = canSearchOrgNameEn || canSearchOrgNameAr;
        var canSearchEmail = !query.RestrictedFields.Contains("Email");
        var canSearchPhone = !query.RestrictedFields.Contains("Phone");
        var canSearchTier = !query.RestrictedFields.Contains("CommercialTierCode");
        var canSearchNotes = !query.RestrictedFields.Contains("CommercialNotes");

        var scopedQuery = await CrmExportVisibilityHelper.TryApplyRecordVisibilityAsync(
            db.AccountContactRefs.AsNoTracking()
                .Where(x => !x.IsDeleted && x.TenantId == query.TenantId),
            query.TenantId,
            CrmGrantEntityType.Account,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (scopedQuery is null)
            yield break;

        var baseQuery = scopedQuery;
        IReadOnlyCollection<Guid>? postFilterFallbackContactIds = null;

        if (needle is not null)
        {
            if (
                !canSearchOrgName
                && !canSearchEmail
                && !canSearchPhone
                && !canSearchTier
                && !canSearchNotes
            )
                yield break;

            IReadOnlyList<Guid>? contactMatches =
                (canSearchOrgName || canSearchEmail || canSearchPhone)
                    ? await contactReadService.SearchContactIdsAsync(
                        needle,
                        "Organization",
                        canSearchOrgName,
                        canSearchEmail,
                        canSearchPhone,
                        5000,
                        ct
                    )
                    : null;

            if (contactMatches is not null)
            {
                if (contactMatches.Count == 0 && !canSearchTier && !canSearchNotes)
                    yield break;

                baseQuery = baseQuery.Where(x =>
                    contactMatches.Contains(x.CanonicalContactId)
                    || (
                        canSearchTier
                        && x.CommercialTierCode != null
                        && x.CommercialTierCode.Contains(needle)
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
                postFilterFallbackContactIds = Array.Empty<Guid>();
            }
        }

        var needSummary =
            postFilterFallbackContactIds is not null
            || selected is null
            || selected.Contains("OrganizationNameEn")
            || selected.Contains("OrganizationNameAr");
        var needContacts =
            postFilterFallbackContactIds is not null
            || selected is null
            || selected.Contains("Email")
            || selected.Contains("Phone");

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

            var pageContactIds = page.Select(x => x.CanonicalContactId).Distinct().ToList();
            var summaries = needSummary
                ? await CrmDataExchangeHelpers.BatchResolveContactSummariesAsync(
                    contactReadService,
                    pageContactIds,
                    ct
                )
                : new Dictionary<Guid, CrmContactMaskedSummaryDto>();
            var contacts = needContacts
                ? await CrmDataExchangeHelpers.BatchResolveContactPrimaryContactsAsync(
                    contactReadService,
                    pageContactIds,
                    ct
                )
                : new Dictionary<Guid, (string? Email, string? Phone)>();

            foreach (var x in page)
            {
                if (remaining <= 0)
                    yield break;

                summaries.TryGetValue(x.CanonicalContactId, out var summary);
                contacts.TryGetValue(x.CanonicalContactId, out var contact);
                var email = contact.Email;
                var phone = contact.Phone;

                if (postFilterFallbackContactIds is not null && needle is not null)
                {
                    var matched =
                        (
                            canSearchOrgNameEn
                            && (
                                summary?.LegalNameEn?.Contains(
                                    needle,
                                    StringComparison.OrdinalIgnoreCase
                                ) ?? false
                            )
                        )
                        || (
                            canSearchOrgNameAr
                            && (
                                summary?.LegalNameAr?.Contains(
                                    needle,
                                    StringComparison.OrdinalIgnoreCase
                                ) ?? false
                            )
                        )
                        || (
                            canSearchTier
                            && (
                                x.CommercialTierCode?.Contains(
                                    needle,
                                    StringComparison.OrdinalIgnoreCase
                                ) ?? false
                            )
                        )
                        || (
                            canSearchNotes
                            && (
                                x.CommercialNotes?.Contains(
                                    needle,
                                    StringComparison.OrdinalIgnoreCase
                                ) ?? false
                            )
                        )
                        || (
                            canSearchEmail
                            && (
                                email?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false
                            )
                        )
                        || (
                            canSearchPhone
                            && (
                                phone?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false
                            )
                        );
                    if (!matched)
                        continue;
                }

                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Id",
                    x.Id.ToString()
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "OrganizationNameEn",
                    summary?.LegalNameEn
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "OrganizationNameAr",
                    summary?.LegalNameAr
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Email",
                    email
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Phone",
                    phone
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CommercialTierCode",
                    x.CommercialTierCode
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "PreferredCurrencyCode",
                    x.PreferredCurrencyCode
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CommercialNotes",
                    x.CommercialNotes
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "IsActive",
                    x.IsActive ? "true" : "false"
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ContactTypeSnapshot",
                    x.ContactTypeSnapshot.ToString()
                );
                CrmDataExchangeHelpers.AddAuditTimestampColumns(
                    row,
                    selected,
                    query.RestrictedFields,
                    x.CreatedAt,
                    x.ModifiedAt
                );
                yield return row;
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

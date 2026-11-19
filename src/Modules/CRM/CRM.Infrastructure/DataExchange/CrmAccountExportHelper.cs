using System.Runtime.CompilerServices;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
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
        ICrmPartyReadService partyReadService,
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var needle = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var canSearchOrgNameEn = !query.RestrictedFields.Contains("OrganizationNameEn");
        var canSearchOrgNameAr = !query.RestrictedFields.Contains("OrganizationNameAr");
        var canSearchOrgName = canSearchOrgNameEn || canSearchOrgNameAr;
        var canSearchEmail = !query.RestrictedFields.Contains("Email");
        var canSearchPhone = !query.RestrictedFields.Contains("Phone");
        var canSearchTier = !query.RestrictedFields.Contains("CommercialTierCode");
        var canSearchNotes = !query.RestrictedFields.Contains("CommercialNotes");

        var baseQuery = db
            .AccountPartyRefs.AsNoTracking()
            .Where(x => !x.IsDeleted && x.TenantId == query.TenantId);
        IReadOnlyCollection<Guid>? postFilterFallbackPartyIds = null;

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

            IReadOnlyList<Guid>? partyMatches =
                (canSearchOrgName || canSearchEmail || canSearchPhone)
                    ? await partyReadService.SearchPartyIdsAsync(
                        needle,
                        "Organization",
                        canSearchOrgName,
                        canSearchEmail,
                        canSearchPhone,
                        5000,
                        ct
                    )
                    : null;

            if (partyMatches is not null)
            {
                if (partyMatches.Count == 0 && !canSearchTier && !canSearchNotes)
                    yield break;

                baseQuery = baseQuery.Where(x =>
                    partyMatches.Contains(x.PartyId)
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
                postFilterFallbackPartyIds = Array.Empty<Guid>();
            }
        }

        var needSummary =
            postFilterFallbackPartyIds is not null
            || selected is null
            || selected.Contains("OrganizationNameEn")
            || selected.Contains("OrganizationNameAr");
        var needContacts =
            postFilterFallbackPartyIds is not null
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

            var pagePartyIds = page.Select(x => x.PartyId).Distinct().ToList();
            var summaries = needSummary
                ? await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(
                    partyReadService,
                    pagePartyIds,
                    ct
                )
                : new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
            var contacts = needContacts
                ? await CrmDataExchangeHelpers.BatchResolvePartyPrimaryContactsAsync(
                    partyReadService,
                    pagePartyIds,
                    ct
                )
                : new Dictionary<Guid, (string? Email, string? Phone)>();

            foreach (var x in page)
            {
                if (remaining <= 0)
                    yield break;

                summaries.TryGetValue(x.PartyId, out var summary);
                contacts.TryGetValue(x.PartyId, out var contact);
                var email = contact.Email;
                var phone = contact.Phone;

                if (postFilterFallbackPartyIds is not null && needle is not null)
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
                    "PartyTypeSnapshot",
                    x.PartyTypeSnapshot.ToString()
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

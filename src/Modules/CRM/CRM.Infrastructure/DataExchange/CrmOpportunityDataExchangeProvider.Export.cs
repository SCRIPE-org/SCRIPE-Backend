using System.Globalization;
using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Streaming export implementation for <see cref="CrmOpportunityDataExchangeProvider"/>.
/// </summary>
public sealed partial class CrmOpportunityDataExchangeProvider
{
    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        query = query with
        {
            RestrictedFields = CrmExportVisibilityHelper.ExpandRestrictedFields(
                query.RestrictedFields,
                CrmExportVisibilityHelper.OpportunityAliases
            ),
        };

        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var scopedQuery = await CrmExportVisibilityHelper.TryApplyRecordVisibilityAsync(
            db.Opportunities.AsNoTracking()
                .Where(x => !x.IsDeleted && x.TenantId == query.TenantId),
            query.TenantId,
            CrmGrantEntityType.Opportunity,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (scopedQuery is null)
            yield break;

        var q = scopedQuery;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var canSearchTitle = !query.RestrictedFields.Contains("Title");
            var canSearchStage = !query.RestrictedFields.Contains("StageKey");
            if (!canSearchTitle && !canSearchStage)
                yield break;

            q = q.Where(x =>
                (canSearchTitle && x.Title.Contains(s))
                || (canSearchStage && x.StageKey.Contains(s))
            );
        }

        var needAccount = selected is null || selected.Contains("Account");
        var needLead = selected is null || selected.Contains("Lead");
        var remaining = Math.Max(1, query.MaxRows);
        const int pageSize = 1000;
        DateTime? lastCreatedAt = null;
        Guid? lastId = null;

        while (remaining > 0)
        {
            var take = Math.Min(pageSize, remaining);
            var pageQuery = q;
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

            var contactNames = needAccount
                ? await CrmDataExchangeHelpers.BatchResolveContactNamesAsync(
                    contactReadService,
                    page.Where(x => x.CanonicalContactId.HasValue).Select(x => x.CanonicalContactId!.Value),
                    ct
                )
                : new Dictionary<Guid, string>();
            var leadTitles = needLead
                ? await CrmDataExchangeHelpers.BatchResolveLeadDisplayNamesAsync(
                    db,
                    query.TenantId,
                    page.Where(x => x.LeadId.HasValue).Select(x => x.LeadId!.Value),
                    ct
                )
                : new Dictionary<Guid, string>();

            foreach (var x in page)
            {
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                CrmDataExchangeHelpers.AddTransientEntityIdIfCustomFieldsRequested(
                    row,
                    query,
                    x.Id
                );
                CrmDataExchangeHelpers.TryAddEncryptedIdColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    idEncryption,
                    "Id",
                    x.Id
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Title",
                    x.Title
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Account",
                    x.CanonicalContactId.HasValue && contactNames.TryGetValue(x.CanonicalContactId.Value, out var n)
                        ? n
                        : null
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Lead",
                    x.LeadId.HasValue && leadTitles.TryGetValue(x.LeadId.Value, out var lt)
                        ? lt
                        : null
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "StageKey",
                    x.StageKey
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "DealKind",
                    x.DealKind.ToString()
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "EstimatedAmount",
                    x.EstimatedAmount.ToString(CultureInfo.InvariantCulture)
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CurrencyCode",
                    x.CurrencyCode
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ExpectedCloseDate",
                    x.TargetCloseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Rationale",
                    x.DirectCreateRationale
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CompetitorName",
                    x.CompetitorName
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "LossReasonCode",
                    x.LossReasonCode
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "PrimaryContactRole",
                    x.PrimaryContactRole
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "SolutionFitConfirmed",
                    x.SolutionFitConfirmed ? "true" : "false"
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "DirectCreateSource",
                    x.DirectCreateSource
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ClosedAtUtc",
                    CrmDataExchangeHelpers.FormatUtcTimestamp(x.ClosedAtUtc)
                );
                CrmDataExchangeHelpers.AddAuditTimestampColumns(
                    row,
                    selected,
                    query.RestrictedFields,
                    x.CreatedAt,
                    x.ModifiedAt
                );
                yield return row;
            }

            remaining -= page.Count;
            if (page.Count < take)
                yield break;

            var last = page[^1];
            lastCreatedAt = last.CreatedAt;
            lastId = last.Id;
        }
    }
}

using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Streaming export implementation for <see cref="CrmActivityDataExchangeProvider"/>.
/// </summary>
public sealed partial class CrmActivityDataExchangeProvider
{
    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        if (
            featureChecker is not null
            && !await featureChecker.IsEnabledAsync(query.TenantId, "CRM.Activities.Enabled", ct)
        )
            yield break;

        query = query with
        {
            RestrictedFields = CrmExportVisibilityHelper.ExpandRestrictedFields(
                query.RestrictedFields,
                CrmExportVisibilityHelper.ActivityAliases
            ),
        };

        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var scopedQuery = await CrmExportVisibilityHelper.TryApplyActivityVisibilityAsync(
            db,
            db.SalesActivities.AsNoTracking()
                .Where(x => !x.IsDeleted && x.TenantId == query.TenantId),
            query.TenantId,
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
            var canSearchSummary = !query.RestrictedFields.Contains("Summary");
            var canSearchBody = !query.RestrictedFields.Contains("BodyText");
            if (!canSearchSummary && !canSearchBody)
                yield break;

            q = q.Where(x =>
                (canSearchSummary && x.Summary.Contains(s))
                || (canSearchBody && x.BodyText != null && x.BodyText.Contains(s))
            );
        }

        var needAccount = selected is null || selected.Contains("Account");
        var needLead = selected is null || selected.Contains("Lead");
        var needOpp = selected is null || selected.Contains("Opportunity");

        var remaining = Math.Max(1, query.MaxRows);
        const int pageSize = 1000;
        DateTime? lastOccurredAt = null;
        Guid? lastId = null;

        while (remaining > 0)
        {
            var take = Math.Min(pageSize, remaining);
            var pageQuery = q;
            if (lastOccurredAt.HasValue && lastId.HasValue)
            {
                var cursorDate = lastOccurredAt.Value;
                var cursorId = lastId.Value;
                pageQuery = pageQuery.Where(x =>
                    x.OccurredAtUtc < cursorDate
                    || (x.OccurredAtUtc == cursorDate && x.Id.CompareTo(cursorId) > 0)
                );
            }

            var page = await pageQuery
                .OrderByDescending(x => x.OccurredAtUtc)
                .ThenBy(x => x.Id)
                .Take(take)
                .ToListAsync(ct);
            if (page.Count == 0)
                yield break;

            var accountNames = needAccount
                ? await CrmDataExchangeHelpers.BatchResolveAccountNamesAsync(
                    db,
                    contactReadService,
                    query.TenantId,
                    page.Where(x => x.AccountId.HasValue).Select(x => x.AccountId!.Value),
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

            var oppIds = needOpp
                ? page.Where(x => x.OpportunityId.HasValue)
                    .Select(x => x.OpportunityId!.Value)
                    .Distinct()
                    .ToList()
                : [];
            var oppTitles = new Dictionary<Guid, string>();
            foreach (var chunk in oppIds.Chunk(200))
            {
                var found = await db
                    .Opportunities.AsNoTracking()
                    .Where(o =>
                        o.TenantId == query.TenantId && !o.IsDeleted && chunk.Contains(o.Id)
                    )
                    .Select(o => new { o.Id, o.Title })
                    .ToListAsync(ct);
                foreach (var o in found)
                    oppTitles[o.Id] = o.Title;
            }

            foreach (var x in page)
            {
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var occurredAtFormatted = CrmDataExchangeHelpers.FormatUtcTimestamp(
                    x.OccurredAtUtc
                );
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
                    "ActivityKind",
                    x.ActivityKind.ToString()
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Summary",
                    x.Summary
                );
                var isPiiRedacted =
                    x.ContainsPii
                    && (
                        query.RestrictedFields.Contains("ContainsPii")
                        || query.RestrictedFields.Contains("BodyText")
                    );

                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "BodyText",
                    isPiiRedacted ? null : x.BodyText
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Account",
                    x.AccountId.HasValue
                    && accountNames.TryGetValue(x.AccountId.Value, out var accName)
                        ? accName
                        : null
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Lead",
                    x.LeadId.HasValue && leadTitles.TryGetValue(x.LeadId.Value, out var leadTitle)
                        ? leadTitle
                        : null
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Opportunity",
                    x.OpportunityId.HasValue
                    && oppTitles.TryGetValue(x.OpportunityId.Value, out var oppTitle)
                        ? oppTitle
                        : null
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "OccurredAtUtc",
                    occurredAtFormatted
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ContainsPii",
                    x.ContainsPii ? "true" : "false"
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ActorDisplaySnapshot",
                    x.ActorDisplaySnapshot
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CreatedAt",
                    occurredAtFormatted
                );
                yield return row;
            }

            remaining -= page.Count;
            if (page.Count < take)
                yield break;

            var last = page[^1];
            lastOccurredAt = last.OccurredAtUtc;
            lastId = last.Id;
        }
    }
}

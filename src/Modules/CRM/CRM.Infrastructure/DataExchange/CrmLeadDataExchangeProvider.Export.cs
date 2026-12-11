using System.Globalization;
using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Streaming export implementation for <see cref="CrmLeadDataExchangeProvider"/>.
/// </summary>
public sealed partial class CrmLeadDataExchangeProvider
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
                CrmExportVisibilityHelper.LeadAliases
            ),
        };

        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var scopedQuery = await CrmExportVisibilityHelper.TryApplyRecordVisibilityAsync(
            db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId == query.TenantId),
            query.TenantId,
            CrmGrantEntityType.Lead,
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
            var canSearchCompany = !query.RestrictedFields.Contains("CompanyName");
            var canSearchEmail = !query.RestrictedFields.Contains("Email");
            if (!canSearchTitle && !canSearchCompany && !canSearchEmail)
                yield break;

            q = q.Where(x =>
                (canSearchTitle && x.Title != null && x.Title.Contains(s))
                || (canSearchCompany && x.CompanyName != null && x.CompanyName.Contains(s))
                || (canSearchEmail && x.Email != null && x.Email.Contains(s))
            );
        }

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
                    "FirstName",
                    x.FirstName
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "LastName",
                    x.LastName
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "CompanyName",
                    x.CompanyName
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Email",
                    x.Email
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Phone",
                    x.Phone
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Source",
                    x.Source
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "EstimatedValue",
                    x.EstimatedValue?.ToString(CultureInfo.InvariantCulture)
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Currency",
                    x.Currency
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Status",
                    x.Status.ToString()
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "Notes",
                    x.Notes
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "QualificationDecision",
                    x.QualificationDecision?.ToString()
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "QualificationNotes",
                    x.QualificationNotes
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "DisqualificationReasonCode",
                    x.DisqualificationReasonCode
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "DisqualificationReason",
                    x.DisqualificationReason
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "QualifiedAtUtc",
                    CrmDataExchangeHelpers.FormatUtcTimestamp(x.QualifiedAtUtc)
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "DisqualifiedAtUtc",
                    CrmDataExchangeHelpers.FormatUtcTimestamp(x.DisqualifiedAtUtc)
                );
                CrmDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    query.RestrictedFields,
                    "ConvertedAtUtc",
                    CrmDataExchangeHelpers.FormatUtcTimestamp(x.ConvertedAtUtc)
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

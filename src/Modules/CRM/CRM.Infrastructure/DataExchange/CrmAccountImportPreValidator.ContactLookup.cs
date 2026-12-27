using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Existing account ID and Contacts Organization batch lookup helpers for <see cref="CrmAccountImportPreValidator"/>.
/// </summary>
internal static partial class CrmAccountImportPreValidator
{
    private static async Task<Dictionary<Guid, CrmAccountContactRef>> LoadExistingByAccountIdAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var directTargetIds = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty)
                directTargetIds.Add(extId);
            if (
                CrmDataExchangeHelpers.GetValue(r.Values, "Id") is { } idStr
                && Guid.TryParse(idStr, out var rawId)
                && rawId != Guid.Empty
            )
                directTargetIds.Add(rawId);
        }

        var existingByAccountId = new Dictionary<Guid, CrmAccountContactRef>();
        foreach (var chunk in directTargetIds.Chunk(200))
        {
            foreach (
                var acc in await db
                    .AccountContactRefs.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                existingByAccountId[acc.Id] = acc;
        }

        return existingByAccountId;
    }

    private static async Task<(
        Dictionary<Guid, CrmAccountContactRef> PreExistingByContactId,
        List<BatchContactEnsureRequestItem> BatchItems
    )> ResolveAccountContactBatchItemsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        string entityKey,
        Dictionary<int, PreValidatedAccountRow> preValidated,
        HashSet<int> failedRows,
        List<DataExchangeRowOutcome> outcomes
    )
    {
        var candidateOrgNames = preValidated
            .Where(kv =>
                kv.Value.DirectMatch is null && !string.IsNullOrWhiteSpace(kv.Value.OrgNameEn)
            )
            .Select(kv => kv.Value.OrgNameEn!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        CrmContactBatchMatchResult? contactLookup =
            candidateOrgNames.Count > 0
                ? await contactReadService.ResolveContactIdsBatchAsync(
                    "Organization",
                    candidateOrgNames,
                    Array.Empty<string>(),
                    context.CancellationToken
                )
                : null;

        var preExistingByContactId = new Dictionary<Guid, CrmAccountContactRef>();
        if (contactLookup is { ByName.Count: > 0 })
        {
            foreach (var chunk in contactLookup.ByName.Values.Distinct().Chunk(200))
            {
                foreach (
                    var acc in await db
                        .AccountContactRefs.Where(x =>
                            !x.IsDeleted
                            && x.TenantId == context.TenantId
                            && chunk.Contains(x.CanonicalContactId)
                        )
                        .ToListAsync(context.CancellationToken)
                )
                    preExistingByContactId[acc.CanonicalContactId] = acc;
            }
        }

        var batchItems = new List<BatchContactEnsureRequestItem>(rows.Count);
        foreach (var row in rows)
        {
            if (
                failedRows.Contains(row.RowNumber)
                || !preValidated.TryGetValue(row.RowNumber, out var valid)
                || valid.DirectMatch is not null
            )
                continue;

            CrmAccountContactRef? existingByName = null;
            if (
                contactLookup is not null
                && !string.IsNullOrWhiteSpace(valid.OrgNameEn)
                && contactLookup.ByName.TryGetValue(valid.OrgNameEn, out var existingContactId)
                && preExistingByContactId.TryGetValue(existingContactId, out var matchedAcc)
            )
            {
                existingByName = matchedAcc;
            }

            if (context.Mode == DataExchangeImportMode.Update)
            {
                if (existingByName is not null)
                    preValidated[row.RowNumber] = valid with { DirectMatch = existingByName };
                else
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "RECORD_NOT_FOUND",
                            "OrganizationNameEn",
                            "Matching commercial account was not found."
                        )
                    );
                    failedRows.Add(row.RowNumber);
                }
                continue;
            }
            if (context.Mode == DataExchangeImportMode.Insert && existingByName is not null)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "DUPLICATE_ACCOUNT",
                        "OrganizationNameEn",
                        "Commercial account already exists for this organization."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }
            if (existingByName is not null)
            {
                preValidated[row.RowNumber] = valid with { DirectMatch = existingByName };
                continue;
            }

            if (!string.IsNullOrWhiteSpace(valid.OrgNameEn))
            {
                batchItems.Add(
                    new BatchContactEnsureRequestItem(
                        row.RowNumber,
                        "Organization",
                        valid.OrgNameEn,
                        valid.OrgNameAr,
                        CrmDataExchangeHelpers.NormalizeEmail(
                            CrmDataExchangeHelpers.GetValue(row.Values, "Email")
                        ),
                        CrmDataExchangeHelpers.NormalizePhone(
                            CrmDataExchangeHelpers.GetValue(row.Values, "Phone")
                        ),
                        row.ExternalKey,
                        CrmDataExchangeHelpers.ComputeStableCorrelationKey(
                            context.TenantId,
                            context.JobId,
                            entityKey,
                            row.RowNumber,
                            valid.OrgNameEn
                        )
                    )
                );
            }
        }

        return (preExistingByContactId, batchItems);
    }
}

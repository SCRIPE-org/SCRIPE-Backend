using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Existing contact ID and Contacts Person batch lookup helpers for <see cref="CrmContactImportPreValidator"/>.
/// </summary>
internal static partial class CrmContactImportPreValidator
{
    private static async Task<Dictionary<Guid, CrmPersonContactRef>> LoadExistingByContactIdAsync(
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

        var existingByContactId = new Dictionary<Guid, CrmPersonContactRef>();
        foreach (var chunk in directTargetIds.Chunk(200))
        {
            foreach (
                var c in await db
                    .PersonContactRefs.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                existingByContactId[c.Id] = c;
        }

        return existingByContactId;
    }

    private static async Task<(
        Dictionary<Guid, CrmPersonContactRef> PreExistingByPersonId,
        List<BatchContactEnsureRequestItem> BatchItems
    )> ResolveContactContactBatchItemsAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        string entityKey,
        Dictionary<int, PreValidatedContactRow> preValidated,
        HashSet<int> failedRows,
        List<DataExchangeRowOutcome> outcomes
    )
    {
        var unresolved = preValidated.Where(kv => kv.Value.DirectMatch is null).ToList();
        var names = unresolved
            .Select(kv => kv.Value.FullNameEn)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var emails = unresolved
            .Select(kv =>
                CrmDataExchangeHelpers.NormalizeEmail(
                    CrmDataExchangeHelpers.GetValue(
                        rows.First(x => x.RowNumber == kv.Key).Values,
                        "Email"
                    )
                )
            )
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        CrmContactBatchMatchResult? contactLookup =
            (names.Count > 0 || emails.Count > 0)
                ? await contactReadService.ResolveContactIdsBatchAsync(
                    "Person",
                    names,
                    emails,
                    context.CancellationToken
                )
                : null;

        var preExistingByPersonId = new Dictionary<Guid, CrmPersonContactRef>();
        if (contactLookup is not null)
        {
            foreach (
                var chunk in contactLookup
                    .ByEmail.Values.Concat(contactLookup.ByName.Values)
                    .Distinct()
                    .Chunk(200)
            )
            {
                foreach (
                    var c in await db
                        .PersonContactRefs.Where(x =>
                            !x.IsDeleted
                            && x.TenantId == context.TenantId
                            && chunk.Contains(x.PersonContactId)
                        )
                        .ToListAsync(context.CancellationToken)
                )
                    preExistingByPersonId[c.PersonContactId] = c;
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

            var normalizedEmail = CrmDataExchangeHelpers.NormalizeEmail(
                CrmDataExchangeHelpers.GetValue(row.Values, "Email")
            );
            CrmPersonContactRef? preMatched = null;
            if (contactLookup is not null)
            {
                Guid? matchedPid = null;
                if (
                    normalizedEmail is not null
                    && contactLookup.ByEmail.TryGetValue(normalizedEmail, out var byEm)
                )
                    matchedPid = byEm;
                else if (
                    !string.IsNullOrWhiteSpace(valid.FullNameEn)
                    && contactLookup.ByName.TryGetValue(valid.FullNameEn, out var byNm)
                )
                    matchedPid = byNm;

                if (matchedPid.HasValue)
                    preExistingByPersonId.TryGetValue(matchedPid.Value, out preMatched);
            }

            if (context.Mode == DataExchangeImportMode.Update)
            {
                if (preMatched is not null)
                    preValidated[row.RowNumber] = valid with { DirectMatch = preMatched };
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
                            "Email",
                            "Matching commercial contact was not found."
                        )
                    );
                    failedRows.Add(row.RowNumber);
                }
                continue;
            }

            if (context.Mode == DataExchangeImportMode.Insert && preMatched is not null)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "DUPLICATE_CONTACT",
                        "Email",
                        "Commercial contact already exists for this person."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }

            if (preMatched is not null)
            {
                preValidated[row.RowNumber] = valid with { DirectMatch = preMatched };
                continue;
            }

            if (!string.IsNullOrWhiteSpace(valid.FullNameEn))
            {
                var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
                batchItems.Add(
                    new BatchContactEnsureRequestItem(
                        row.RowNumber,
                        "Person",
                        valid.FullNameEn,
                        valid.FullNameAr,
                        normalizedEmail,
                        CrmDataExchangeHelpers.NormalizePhone(rawPhone),
                        row.ExternalKey,
                        CrmDataExchangeHelpers.ComputeStableCorrelationKey(
                            context.TenantId,
                            context.JobId,
                            entityKey,
                            row.RowNumber,
                            normalizedEmail ?? valid.FullNameEn
                        )
                    )
                );
            }
        }

        return (preExistingByPersonId, batchItems);
    }
}

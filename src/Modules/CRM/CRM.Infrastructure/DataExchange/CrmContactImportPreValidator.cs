using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validates Contact rows and batch-resolves PartyKernel Person entities before writes.
/// </summary>
internal static class CrmContactImportPreValidator
{
    public static async Task<(
        Dictionary<Guid, CrmContactPartyRef> ExistingByContactId,
        Dictionary<Guid, CrmContactPartyRef> PreExistingByPersonId,
        Dictionary<int, PreValidatedContactRow> PreValidated,
        HashSet<int> FailedRows,
        List<BatchPartyEnsureRequestItem> BatchItems
    )> PrepareChunkAsync(
        CRMDbContext db,
        ICrmPartyReadService partyReadService,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        string entityKey,
        List<DataExchangeRowOutcome> outcomes
    )
    {
        var directTargetIds = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty)
                directTargetIds.Add(extId);
            if (CrmDataExchangeHelpers.GetValue(r.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && rawId != Guid.Empty)
                directTargetIds.Add(rawId);
        }

        var existingByContactId = new Dictionary<Guid, CrmContactPartyRef>();
        foreach (var chunk in directTargetIds.Chunk(200))
        {
            foreach (var c in await db.ContactPartyRefs.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.Id)).ToListAsync(context.CancellationToken))
                existingByContactId[c.Id] = c;
        }

        var preValidated = new Dictionary<int, PreValidatedContactRow>(rows.Count);
        var failedRows = new HashSet<int>();

        foreach (var row in rows)
        {
            var fullNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameEn");
            var fullNameAr = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameAr");
            var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
            if (rawEmail is not null && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid."));
                failedRows.Add(row.RowNumber);
                continue;
            }

            var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
            if (rawPhone is not null && !CrmDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 40, out var phoneErrCode, out var phoneErrMsg))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "Phone", phoneErrMsg));
                failedRows.Add(row.RowNumber);
                continue;
            }

            row.ResolvedLookups.TryGetValue("PrimaryAccount", out var accountId);
            Guid? primaryAccountId = accountId != Guid.Empty ? accountId : null;
            if (!primaryAccountId.HasValue && CrmDataExchangeHelpers.GetValue(row.Values, "PrimaryAccount") is { } rawAcc)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "LOOKUP_NOT_FOUND", "PrimaryAccount", $"Primary Account '{rawAcc}' was not found."));
                failedRows.Add(row.RowNumber);
                continue;
            }

            bool? parsedIsActive = null;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeRaw)
            {
                if (!CrmDataExchangeHelpers.TryParseBool(activeRaw, out var activeVal))
                {
                    outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_BOOLEAN", "IsActive", "IsActive must be true or false."));
                    failedRows.Add(row.RowNumber);
                    continue;
                }
                parsedIsActive = activeVal;
            }

            CrmContactPartyRef? directMatch = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (row.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && existingByContactId.TryGetValue(extId, out var byExt))
                    directMatch = byExt;
                else if (CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && existingByContactId.TryGetValue(rawId, out var byId))
                    directMatch = byId;
            }

            if (directMatch is null && string.IsNullOrWhiteSpace(fullNameEn))
            {
                outcomes.Add(new DataExchangeRowOutcome(
                    row.RowNumber, false, null, false, row.ExternalKey,
                    context.Mode == DataExchangeImportMode.Update ? "RECORD_NOT_FOUND" : "REQUIRED_FIELD",
                    "FullNameEn",
                    context.Mode == DataExchangeImportMode.Update ? "Matching commercial contact was not found." : "FullNameEn is required."
                ));
                failedRows.Add(row.RowNumber);
                continue;
            }

            preValidated[row.RowNumber] = new PreValidatedContactRow(fullNameEn, fullNameAr, primaryAccountId, parsedIsActive, directMatch);
        }

        var unresolved = preValidated.Where(kv => kv.Value.DirectMatch is null).ToList();
        var names = unresolved.Select(kv => kv.Value.FullNameEn).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var emails = unresolved.Select(kv => CrmDataExchangeHelpers.NormalizeEmail(CrmDataExchangeHelpers.GetValue(rows.First(x => x.RowNumber == kv.Key).Values, "Email")))
            .Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        CrmPartyBatchMatchResult? partyLookup = (names.Count > 0 || emails.Count > 0)
            ? await partyReadService.ResolvePartyIdsBatchAsync("Person", names, emails, context.CancellationToken)
            : null;

        var preExistingByPersonId = new Dictionary<Guid, CrmContactPartyRef>();
        if (partyLookup is not null)
        {
            foreach (var chunk in partyLookup.ByEmail.Values.Concat(partyLookup.ByName.Values).Distinct().Chunk(200))
            {
                foreach (var c in await db.ContactPartyRefs.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.PersonPartyId)).ToListAsync(context.CancellationToken))
                    preExistingByPersonId[c.PersonPartyId] = c;
            }
        }

        var batchItems = new List<BatchPartyEnsureRequestItem>(rows.Count);
        foreach (var row in rows)
        {
            if (failedRows.Contains(row.RowNumber) || !preValidated.TryGetValue(row.RowNumber, out var valid) || valid.DirectMatch is not null)
                continue;

            var normalizedEmail = CrmDataExchangeHelpers.NormalizeEmail(CrmDataExchangeHelpers.GetValue(row.Values, "Email"));
            CrmContactPartyRef? preMatched = null;
            if (partyLookup is not null)
            {
                Guid? matchedPid = null;
                if (normalizedEmail is not null && partyLookup.ByEmail.TryGetValue(normalizedEmail, out var byEm))
                    matchedPid = byEm;
                else if (!string.IsNullOrWhiteSpace(valid.FullNameEn) && partyLookup.ByName.TryGetValue(valid.FullNameEn, out var byNm))
                    matchedPid = byNm;

                if (matchedPid.HasValue)
                    preExistingByPersonId.TryGetValue(matchedPid.Value, out preMatched);
            }

            if (context.Mode == DataExchangeImportMode.Update)
            {
                if (preMatched is not null) preValidated[row.RowNumber] = valid with { DirectMatch = preMatched };
                else { outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Email", "Matching commercial contact was not found.")); failedRows.Add(row.RowNumber); }
                continue;
            }

            if (context.Mode == DataExchangeImportMode.Insert && preMatched is not null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_CONTACT", "Email", "Commercial contact already exists for this person."));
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
                batchItems.Add(new BatchPartyEnsureRequestItem(
                    row.RowNumber, "Person", valid.FullNameEn, valid.FullNameAr, normalizedEmail,
                    CrmDataExchangeHelpers.NormalizePhone(rawPhone), row.ExternalKey,
                    CrmDataExchangeHelpers.ComputeStableCorrelationKey(context.TenantId, context.JobId, entityKey, row.RowNumber, normalizedEmail ?? valid.FullNameEn)
                ));
            }
        }

        return (existingByContactId, preExistingByPersonId, preValidated, failedRows, batchItems);
    }
}

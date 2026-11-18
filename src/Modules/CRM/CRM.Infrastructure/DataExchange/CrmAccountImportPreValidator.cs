using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validates Account rows and batch-resolves PartyKernel Organization entities before writes.
/// </summary>
internal static class CrmAccountImportPreValidator
{
    private static readonly string[] AllowedCommercialTiers = ["Standard", "Silver", "Gold", "Platinum", "Enterprise"];

    public static bool TryResolveCommercialTier(string? raw, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return false;

        var key = SpreadsheetValueNormalizer.NormalizeTokenKey(raw);
        foreach (var tier in AllowedCommercialTiers)
        {
            if (string.Equals(SpreadsheetValueNormalizer.NormalizeTokenKey(tier), key, StringComparison.Ordinal))
            {
                canonical = tier;
                return true;
            }
        }
        return false;
    }

    public static async Task<(
        Dictionary<Guid, CrmAccountPartyRef> ExistingByAccountId,
        Dictionary<Guid, CrmAccountPartyRef> PreExistingByPartyId,
        Dictionary<int, PreValidatedAccountRow> PreValidated,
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
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty) directTargetIds.Add(extId);
            if (CrmDataExchangeHelpers.GetValue(r.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && rawId != Guid.Empty) directTargetIds.Add(rawId);
        }

        var existingByAccountId = new Dictionary<Guid, CrmAccountPartyRef>();
        foreach (var chunk in directTargetIds.Chunk(200))
        {
            foreach (var acc in await db.AccountPartyRefs.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.Id)).ToListAsync(context.CancellationToken))
                existingByAccountId[acc.Id] = acc;
        }

        var preValidated = new Dictionary<int, PreValidatedAccountRow>(rows.Count);
        var failedRows = new HashSet<int>();

        foreach (var row in rows)
        {
            var orgNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "OrganizationNameEn");
            var orgNameAr = CrmDataExchangeHelpers.GetValue(row.Values, "OrganizationNameAr");

            if (CrmDataExchangeHelpers.GetValue(row.Values, "Email") is { } rawEmail && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid."));
                failedRows.Add(row.RowNumber);
                continue;
            }
            if (CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } rawPhone && !CrmDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 40, out var phoneErrCode, out var phoneErrMsg))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "Phone", phoneErrMsg));
                failedRows.Add(row.RowNumber);
                continue;
            }

            string? canonicalTier = null;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "CommercialTierCode") is { } rawTier)
            {
                if (!TryResolveCommercialTier(rawTier, out var resolvedTier))
                {
                    outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ENUM_VALUE", "CommercialTierCode", $"CommercialTierCode '{rawTier}' must be one of: Standard, Silver, Gold, Platinum, Enterprise."));
                    failedRows.Add(row.RowNumber);
                    continue;
                }
                canonicalTier = resolvedTier;
            }

            var preferredCurrency = CrmDataExchangeHelpers.GetValue(row.Values, "PreferredCurrencyCode")?.ToUpperInvariant();
            if (preferredCurrency is { Length: > 3 })
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "PreferredCurrencyCode", $"PreferredCurrencyCode '{preferredCurrency}' must be a 3-letter ISO code."));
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

            CrmAccountPartyRef? directMatch = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (row.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && existingByAccountId.TryGetValue(extId, out var byExt))
                    directMatch = byExt;
                else if (CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && existingByAccountId.TryGetValue(rawId, out var byId))
                    directMatch = byId;
            }

            if (context.Mode == DataExchangeImportMode.Update && directMatch is null && string.IsNullOrWhiteSpace(orgNameEn))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "OrganizationNameEn", "Matching commercial account was not found."));
                failedRows.Add(row.RowNumber);
                continue;
            }
            if (directMatch is null && string.IsNullOrWhiteSpace(orgNameEn))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "REQUIRED_FIELD", "OrganizationNameEn", "OrganizationNameEn is required."));
                failedRows.Add(row.RowNumber);
                continue;
            }

            preValidated[row.RowNumber] = new PreValidatedAccountRow(orgNameEn, orgNameAr, canonicalTier, preferredCurrency, parsedIsActive, directMatch);
        }

        var candidateOrgNames = preValidated.Where(kv => kv.Value.DirectMatch is null && !string.IsNullOrWhiteSpace(kv.Value.OrgNameEn))
            .Select(kv => kv.Value.OrgNameEn!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        CrmPartyBatchMatchResult? partyLookup = candidateOrgNames.Count > 0
            ? await partyReadService.ResolvePartyIdsBatchAsync("Organization", candidateOrgNames, Array.Empty<string>(), context.CancellationToken)
            : null;

        var preExistingByPartyId = new Dictionary<Guid, CrmAccountPartyRef>();
        if (partyLookup is { ByName.Count: > 0 })
        {
            foreach (var chunk in partyLookup.ByName.Values.Distinct().Chunk(200))
            {
                foreach (var acc in await db.AccountPartyRefs.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.PartyId)).ToListAsync(context.CancellationToken))
                    preExistingByPartyId[acc.PartyId] = acc;
            }
        }

        var batchItems = new List<BatchPartyEnsureRequestItem>(rows.Count);
        foreach (var row in rows)
        {
            if (failedRows.Contains(row.RowNumber) || !preValidated.TryGetValue(row.RowNumber, out var valid) || valid.DirectMatch is not null)
                continue;

            CrmAccountPartyRef? existingByName = null;
            if (partyLookup is not null && !string.IsNullOrWhiteSpace(valid.OrgNameEn)
                && partyLookup.ByName.TryGetValue(valid.OrgNameEn, out var existingPartyId)
                && preExistingByPartyId.TryGetValue(existingPartyId, out var matchedAcc))
            {
                existingByName = matchedAcc;
            }

            if (context.Mode == DataExchangeImportMode.Update)
            {
                if (existingByName is not null) preValidated[row.RowNumber] = valid with { DirectMatch = existingByName };
                else { outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "OrganizationNameEn", "Matching commercial account was not found.")); failedRows.Add(row.RowNumber); }
                continue;
            }
            if (context.Mode == DataExchangeImportMode.Insert && existingByName is not null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_ACCOUNT", "OrganizationNameEn", "Commercial account already exists for this organization."));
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
                batchItems.Add(new BatchPartyEnsureRequestItem(
                    row.RowNumber, "Organization", valid.OrgNameEn, valid.OrgNameAr,
                    CrmDataExchangeHelpers.NormalizeEmail(CrmDataExchangeHelpers.GetValue(row.Values, "Email")),
                    CrmDataExchangeHelpers.NormalizePhone(CrmDataExchangeHelpers.GetValue(row.Values, "Phone")),
                    row.ExternalKey,
                    CrmDataExchangeHelpers.ComputeStableCorrelationKey(context.TenantId, context.JobId, entityKey, row.RowNumber, valid.OrgNameEn)
                ));
            }
        }

        return (existingByAccountId, preExistingByPartyId, preValidated, failedRows, batchItems);
    }
}

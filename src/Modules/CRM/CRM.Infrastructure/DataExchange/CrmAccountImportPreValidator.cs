using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validates Account rows and batch-resolves Contacts Organization entities before writes.
/// </summary>
internal static partial class CrmAccountImportPreValidator
{
    private static readonly string[] AllowedCommercialTiers =
    [
        "Standard",
        "Silver",
        "Gold",
        "Platinum",
        "Enterprise",
    ];

    public static bool TryResolveCommercialTier(string? raw, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return false;

        var key = SpreadsheetValueNormalizer.NormalizeTokenKey(raw);
        foreach (var tier in AllowedCommercialTiers)
        {
            if (
                string.Equals(
                    SpreadsheetValueNormalizer.NormalizeTokenKey(tier),
                    key,
                    StringComparison.Ordinal
                )
            )
            {
                canonical = tier;
                return true;
            }
        }
        return false;
    }

    public static async Task<(
        Dictionary<Guid, CrmAccountContactRef> ExistingByAccountId,
        Dictionary<Guid, CrmAccountContactRef> PreExistingByContactId,
        Dictionary<int, PreValidatedAccountRow> PreValidated,
        HashSet<int> FailedRows,
        List<BatchContactEnsureRequestItem> BatchItems
    )> PrepareChunkAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        string entityKey,
        List<DataExchangeRowOutcome> outcomes
    )
    {
        var existingByAccountId = await LoadExistingByAccountIdAsync(db, rows, context);
        var preValidated = new Dictionary<int, PreValidatedAccountRow>(rows.Count);
        var failedRows = new HashSet<int>();

        foreach (var row in rows)
        {
            var orgNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "OrganizationNameEn");
            var orgNameAr = CrmDataExchangeHelpers.GetValue(row.Values, "OrganizationNameAr");

            if (
                CrmDataExchangeHelpers.GetValue(row.Values, "Email") is { } rawEmail
                && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256)
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "INVALID_EMAIL",
                        "Email",
                        $"Email '{rawEmail}' is invalid."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }
            if (
                CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } rawPhone
                && !CrmDataExchangeHelpers.TryValidatePhoneNumber(
                    rawPhone,
                    40,
                    out var phoneErrCode,
                    out var phoneErrMsg
                )
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        phoneErrCode,
                        "Phone",
                        phoneErrMsg
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }

            string? canonicalTier = null;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "CommercialTierCode") is { } rawTier)
            {
                if (!TryResolveCommercialTier(rawTier, out var resolvedTier))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "INVALID_ENUM_VALUE",
                            "CommercialTierCode",
                            $"CommercialTierCode '{rawTier}' must be one of: Standard, Silver, Gold, Platinum, Enterprise."
                        )
                    );
                    failedRows.Add(row.RowNumber);
                    continue;
                }
                canonicalTier = resolvedTier;
            }

            var preferredCurrency = CrmDataExchangeHelpers
                .GetValue(row.Values, "PreferredCurrencyCode")
                ?.ToUpperInvariant();
            if (preferredCurrency is { Length: > 3 })
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "MAX_LENGTH_EXCEEDED",
                        "PreferredCurrencyCode",
                        $"PreferredCurrencyCode '{preferredCurrency}' must be a 3-letter ISO code."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }

            bool? parsedIsActive = null;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeRaw)
            {
                if (!CrmDataExchangeHelpers.TryParseBool(activeRaw, out var activeVal))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "INVALID_BOOLEAN",
                            "IsActive",
                            "IsActive must be true or false."
                        )
                    );
                    failedRows.Add(row.RowNumber);
                    continue;
                }
                parsedIsActive = activeVal;
            }

            CrmAccountContactRef? directMatch = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (
                    row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
                    && existingByAccountId.TryGetValue(extId, out var byExt)
                )
                    directMatch = byExt;
                else if (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out var rawId)
                    && existingByAccountId.TryGetValue(rawId, out var byId)
                )
                    directMatch = byId;
            }

            if (
                context.Mode == DataExchangeImportMode.Update
                && directMatch is null
                && string.IsNullOrWhiteSpace(orgNameEn)
            )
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
                continue;
            }
            if (directMatch is null && string.IsNullOrWhiteSpace(orgNameEn))
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "REQUIRED_FIELD",
                        "OrganizationNameEn",
                        "OrganizationNameEn is required."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }

            preValidated[row.RowNumber] = new PreValidatedAccountRow(
                orgNameEn,
                orgNameAr,
                canonicalTier,
                preferredCurrency,
                parsedIsActive,
                directMatch
            );
        }

        var (preExistingByContactId, batchItems) = await ResolveAccountContactBatchItemsAsync(
            db,
            contactReadService,
            rows,
            context,
            entityKey,
            preValidated,
            failedRows,
            outcomes
        );

        return (existingByAccountId, preExistingByContactId, preValidated, failedRows, batchItems);
    }
}

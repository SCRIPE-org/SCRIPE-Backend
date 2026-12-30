using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validates Contact rows and batch-resolves Contacts Person entities before writes.
/// </summary>
internal static partial class CrmContactImportPreValidator
{
    public static async Task<(
        Dictionary<Guid, CrmPersonContactRef> ExistingByContactId,
        Dictionary<Guid, CrmPersonContactRef> PreExistingByPersonId,
        Dictionary<int, PreValidatedContactRow> PreValidated,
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
        var existingByContactId = await LoadExistingByContactIdAsync(db, rows, context);
        var preValidated = new Dictionary<int, PreValidatedContactRow>(rows.Count);
        var failedRows = new HashSet<int>();

        foreach (var row in rows)
        {
            var fullNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameEn");
            var fullNameAr = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameAr");
            var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
            if (rawEmail is not null && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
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

            var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
            if (
                rawPhone is not null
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

            row.ResolvedLookups.TryGetValue("PrimaryAccount", out var accountId);
            Guid? primaryAccountId = accountId != Guid.Empty ? accountId : null;
            if (
                !primaryAccountId.HasValue
                && CrmDataExchangeHelpers.GetValue(row.Values, "PrimaryAccount") is { } rawAcc
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "PrimaryAccount",
                        $"Primary Account '{rawAcc}' was not found."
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

            CrmPersonContactRef? directMatch = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (
                    row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
                    && existingByContactId.TryGetValue(extId, out var byExt)
                )
                    directMatch = byExt;
                else if (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out var rawId)
                    && existingByContactId.TryGetValue(rawId, out var byId)
                )
                    directMatch = byId;
            }

            if (directMatch is null && string.IsNullOrWhiteSpace(fullNameEn))
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        context.Mode == DataExchangeImportMode.Update
                            ? "RECORD_NOT_FOUND"
                            : "REQUIRED_FIELD",
                        "FullNameEn",
                        context.Mode == DataExchangeImportMode.Update
                            ? "Matching commercial contact was not found."
                            : "FullNameEn is required."
                    )
                );
                failedRows.Add(row.RowNumber);
                continue;
            }

            preValidated[row.RowNumber] = new PreValidatedContactRow(
                fullNameEn,
                fullNameAr,
                primaryAccountId,
                parsedIsActive,
                directMatch
            );
        }

        var (preExistingByPersonId, batchItems) = await ResolveContactContactBatchItemsAsync(
            db,
            contactReadService,
            rows,
            context,
            entityKey,
            preValidated,
            failedRows,
            outcomes
        );

        return (existingByContactId, preExistingByPersonId, preValidated, failedRows, batchItems);
    }
}

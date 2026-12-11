using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Per-row validation and natural-key matching helper for <see cref="CrmLeadImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmLeadImportChunkExecutor
{
    private static bool TryValidateAndResolveRow(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        Dictionary<Guid, CrmLead> existingById,
        Dictionary<string, CrmLead> existingByEmail,
        IIdEncryptionService? idEncryption,
        out DataExchangeRowOutcome? error,
        out string? title,
        out string? email,
        out string? phone,
        out string? currency,
        out CrmLead? existing,
        out decimal? parsedEstimatedValue,
        out LeadStatus? parsedStatus,
        out QualificationDecision? parsedDecision
    )
    {
        error = null;
        existing = null;
        parsedEstimatedValue = null;
        parsedStatus = null;
        parsedDecision = null;
        title = CrmDataExchangeHelpers.GetValue(row.Values, "Title");
        var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
        if (
            !string.IsNullOrWhiteSpace(rawEmail)
            && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256)
        )
        {
            email = null;
            phone = null;
            currency = null;
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "INVALID_EMAIL",
                "Email",
                $"Email '{rawEmail}' is invalid."
            );
            return false;
        }
        email = CrmDataExchangeHelpers.NormalizeEmail(rawEmail);

        var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
        if (
            !CrmDataExchangeHelpers.TryValidatePhoneNumber(
                rawPhone,
                40,
                out var phoneErrCode,
                out var phoneErrMsg
            )
        )
        {
            phone = null;
            currency = null;
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                phoneErrCode,
                "Phone",
                phoneErrMsg
            );
            return false;
        }
        phone = CrmDataExchangeHelpers.NormalizePhone(rawPhone);

        currency = CrmDataExchangeHelpers.GetValue(row.Values, "Currency")?.ToUpperInvariant();
        if (currency is { Length: > 3 })
        {
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "MAX_LENGTH_EXCEEDED",
                "Currency",
                $"Currency '{currency}' must be a 3-letter ISO code."
            );
            return false;
        }

        if (context.Mode != DataExchangeImportMode.Insert)
        {
            if (
                row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
                && existingById.TryGetValue(extId, out var byExt)
            )
                existing = byExt;
            else if (
                CrmDataExchangeHelpers.TryResolveEntityId(
                    row.Values,
                    idEncryption,
                    out var resolvedId
                ) && existingById.TryGetValue(resolvedId, out var byId)
            )
                existing = byId;
        }
        if (
            existing is null
            && email is not null
            && existingByEmail.TryGetValue(email, out var foundByEmail)
        )
            existing = foundByEmail;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
        {
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "DUPLICATE_NATURAL_KEY",
                "Email",
                $"Lead with email '{email}' already exists."
            );
            return false;
        }
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
        {
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "RECORD_NOT_FOUND",
                "Email",
                "Matching lead was not found for Update mode."
            );
            return false;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedValue") is { } evRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseDecimal(evRaw, out var evVal) || evVal < 0m)
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_DECIMAL",
                    "EstimatedValue",
                    "EstimatedValue must be a non-negative decimal value."
                );
                return false;
            }
            parsedEstimatedValue = evVal;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "Status") is { } stRaw)
        {
            if (
                !CrmDataExchangeHelpers.TryResolveEnum<LeadStatus>(stRaw, out var stVal)
                || stVal == LeadStatus.Converted
            )
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_ENUM_VALUE",
                    "Status",
                    "Status must be New, Working, Qualified, or Disqualified."
                );
                return false;
            }
            parsedStatus = stVal;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "QualificationDecision") is { } decRaw)
        {
            if (
                !CrmDataExchangeHelpers.TryResolveEnum<QualificationDecision>(
                    decRaw,
                    out var decVal
                )
            )
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_ENUM_VALUE",
                    "QualificationDecision",
                    "QualificationDecision must be Qualified or Disqualified."
                );
                return false;
            }
            parsedDecision = decVal;
        }

        if (
            parsedStatus.HasValue
            && parsedDecision.HasValue
            && (
                (
                    parsedStatus.Value == LeadStatus.Qualified
                    && parsedDecision.Value == QualificationDecision.Disqualified
                )
                || (
                    parsedStatus.Value == LeadStatus.Disqualified
                    && parsedDecision.Value == QualificationDecision.Qualified
                )
                || (
                    parsedStatus.Value is LeadStatus.New or LeadStatus.Working
                    && parsedDecision.Value
                        is QualificationDecision.Qualified
                            or QualificationDecision.Disqualified
                )
            )
        )
        {
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "CONFLICTING_QUALIFICATION_STATE",
                "QualificationDecision",
                "Status and QualificationDecision are mutually inconsistent."
            );
            return false;
        }

        return true;
    }
}

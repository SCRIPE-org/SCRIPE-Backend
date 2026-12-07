using Core.Application.DataExchange;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Row validation and chunk execution dispatch for <see cref="CrmLeadDataExchangeProvider"/>.
/// </summary>
public sealed partial class CrmLeadDataExchangeProvider
{
    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errs = new List<DataExchangeRowValidationError>();
        var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
        var email = CrmDataExchangeHelpers.NormalizeEmail(rawEmail);
        if (
            !string.IsNullOrWhiteSpace(rawEmail)
            && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256)
        )
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "INVALID_EMAIL",
                    $"Email '{rawEmail}' is invalid."
                )
            );

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } phoneStr
            && !CrmDataExchangeHelpers.TryValidatePhoneNumber(
                phoneStr,
                40,
                out var phoneErrCode,
                out var phoneErrMsg
            )
        )
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "Phone", phoneErrCode, phoneErrMsg));
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "Currency") is { Length: > 3 } currencyStr)
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "Currency",
                    "MAX_LENGTH_EXCEEDED",
                    $"Currency '{currencyStr}' must be a 3-letter ISO code."
                )
            );

        var hasUpdateKey =
            context.Mode == DataExchangeImportMode.Update
            && (
                !string.IsNullOrWhiteSpace(email)
                || row.ResolvedLookups.ContainsKey("ExternalKey")
                || !string.IsNullOrWhiteSpace(row.ExternalKey)
                || (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out _)
                )
            );

        if (context.Mode == DataExchangeImportMode.Update && !hasUpdateKey)
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "MISSING_MATCH_KEY",
                    "Update mode requires Email, Id, or ExternalKey to match existing lead."
                )
            );

        LeadStatus? parsedStatus = null;
        if (CrmDataExchangeHelpers.GetValue(row.Values, "Status") is { } statusStr)
        {
            if (
                CrmDataExchangeHelpers.TryResolveEnum<LeadStatus>(statusStr, out var statusVal)
                && statusVal == LeadStatus.Converted
            )
                errs.Add(
                    CrmDataExchangeHelpers.Error(
                        row,
                        "Status",
                        "TERMINAL_STATUS_NOT_ALLOWED",
                        "Converted status cannot be imported directly; use Convert Lead flow."
                    )
                );
            else if (!CrmDataExchangeHelpers.TryResolveEnum<LeadStatus>(statusStr, out statusVal))
                errs.Add(
                    CrmDataExchangeHelpers.Error(
                        row,
                        "Status",
                        "INVALID_ENUM_VALUE",
                        "Status must be New, Working, Qualified, or Disqualified."
                    )
                );
            else
                parsedStatus = statusVal;
        }

        QualificationDecision? parsedDecision = null;
        if (CrmDataExchangeHelpers.GetValue(row.Values, "QualificationDecision") is { } decisionStr)
        {
            if (
                !CrmDataExchangeHelpers.TryResolveEnum<QualificationDecision>(
                    decisionStr,
                    out var decVal
                )
            )
                errs.Add(
                    CrmDataExchangeHelpers.Error(
                        row,
                        "QualificationDecision",
                        "INVALID_ENUM_VALUE",
                        "QualificationDecision must be Qualified or Disqualified."
                    )
                );
            else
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
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "QualificationDecision",
                    "CONFLICTING_QUALIFICATION_STATE",
                    "Status and QualificationDecision are mutually inconsistent."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedValue") is { } evRaw
            && (!CrmDataExchangeHelpers.TryParseDecimal(evRaw, out var evVal) || evVal < 0m)
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "EstimatedValue",
                    "INVALID_DECIMAL",
                    "EstimatedValue must be a valid non-negative decimal number."
                )
            );
        }

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }

    public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    ) =>
        CrmLeadImportChunkExecutor.ExecuteChunkAsync(
            db,
            rows,
            context,
            currentUser,
            visibilityPolicy,
            restrictedFieldsResolver
        );
}

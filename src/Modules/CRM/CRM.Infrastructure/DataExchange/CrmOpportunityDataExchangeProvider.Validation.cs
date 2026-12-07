using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Row validation and chunk execution dispatch for <see cref="CrmOpportunityDataExchangeProvider"/>.
/// </summary>
public sealed partial class CrmOpportunityDataExchangeProvider
{
    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errs = new List<DataExchangeRowValidationError>();
        var stageKey = CrmDataExchangeHelpers.GetValue(row.Values, "StageKey");
        if (CrmPipelineStage.IsLegacyTerminalStageKey(stageKey))
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "StageKey",
                    "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                    "Closed Won/Lost terminal stages cannot be set via bulk import."
                )
            );

        var hasUpdateKey =
            context.Mode == DataExchangeImportMode.Update
            && (
                row.ResolvedLookups.ContainsKey("ExternalKey")
                || !string.IsNullOrWhiteSpace(row.ExternalKey)
                || (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out _)
                )
            );

        if (
            string.IsNullOrWhiteSpace(CrmDataExchangeHelpers.GetValue(row.Values, "Title"))
            && !hasUpdateKey
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "Title",
                    context.Mode == DataExchangeImportMode.Update
                        ? "MISSING_MATCH_KEY"
                        : "REQUIRED_FIELD",
                    context.Mode == DataExchangeImportMode.Update
                        ? "Update mode requires Title, Id, or ExternalKey."
                        : "Title is required."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedAmount") is { } amtRaw
            && (!CrmDataExchangeHelpers.TryParseDecimal(amtRaw, out var amtVal) || amtVal < 0m)
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "EstimatedAmount",
                    "INVALID_DECIMAL",
                    "EstimatedAmount must be a valid non-negative decimal number."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "ExpectedCloseDate") is { } closeRaw
            && !CrmDataExchangeHelpers.TryParseUtcDateTime(closeRaw, context.TimeZoneId, out _)
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "ExpectedCloseDate",
                    "INVALID_DATE",
                    "ExpectedCloseDate is not a valid date."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "DealKind") is { } dkRaw
            && !CrmDataExchangeHelpers.TryResolveEnum<DealKind>(dkRaw, out _)
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "DealKind",
                    "INVALID_ENUM_VALUE",
                    "DealKind must be NewBusiness, Expansion, Renewal, or Services."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "SolutionFitConfirmed") is { } fitRaw
            && !CrmDataExchangeHelpers.TryParseBool(fitRaw, out _)
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "SolutionFitConfirmed",
                    "INVALID_BOOLEAN",
                    "SolutionFitConfirmed must be true or false."
                )
            );
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "CurrencyCode") is
            { Length: > 3 } currencyRaw
        )
        {
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "CurrencyCode",
                    "MAX_LENGTH_EXCEEDED",
                    $"CurrencyCode '{currencyRaw}' must be a 3-letter ISO code."
                )
            );
        }

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }

    public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    ) =>
        CrmOpportunityImportChunkExecutor.ExecuteChunkAsync(
            db,
            pipelineRepository,
            featureChecker,
            rows,
            context,
            currentUser,
            visibilityPolicy,
            restrictedFieldsResolver
        );
}

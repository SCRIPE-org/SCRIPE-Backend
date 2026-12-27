using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Stage transition and FieldMask PATCH update helper for <see cref="CrmOpportunityImportUpsertHelper"/>.
/// </summary>
internal static partial class CrmOpportunityImportUpsertHelper
{
    public static async Task<DataExchangeRowOutcome> TryUpdateOpportunityAsync(
        CRMDbContext db,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        CrmOpportunity existing,
        CrmPipeline defaultPipeline,
        Dictionary<Guid, CrmPipeline> pipelinesById,
        string? title,
        Guid? accountId,
        Guid? leadId,
        Guid? canonicalContactId,
        DealKind? parsedDealKind,
        decimal? parsedAmount,
        string? currency,
        DateTime? parsedCloseDate,
        bool? parsedSolutionFit,
        DateTime utcNow,
        ICurrentUser? currentUser = null
    )
    {
        Guid? effectiveContactId =
            (CrmDataExchangeHelpers.HasMappedField(context, "Account") && accountId.HasValue)
                ? canonicalContactId
                : existing.CanonicalContactId;

        if (
            CrmDataExchangeHelpers.HasMappedField(context, "StageKey")
            && CrmDataExchangeHelpers.GetValue(row.Values, "StageKey") is { } requestedStageKey
        )
        {
            if (existing.IsClosed)
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "CRM_OPPORTUNITY_CLOSED_LOCKED",
                    "StageKey",
                    "Closed opportunities cannot change stages via bulk import; reopen the opportunity first."
                );

            var oppPipeline = pipelinesById.GetValueOrDefault(existing.PipelineId, defaultPipeline);
            var targetStage = oppPipeline.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase)
            );
            if (targetStage is null)
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_STAGE_KEY",
                    "StageKey",
                    $"Pipeline stage '{requestedStageKey}' was not found."
                );

            if (targetStage.IsTerminalOutcome())
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                    "StageKey",
                    "Closed Won/Lost terminal stages cannot be set via bulk import."
                );

            var targetProposalSort = oppPipeline
                .Stages.FirstOrDefault(s =>
                    s.StageKey.Equals("default.proposal", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".proposal", StringComparison.OrdinalIgnoreCase)
                )
                ?.SortOrder;

            if (targetStage.RequiresVerifiedContact(targetProposalSort) && !effectiveContactId.HasValue)
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                    "Account",
                    "A verified Account must be linked before Proposal or later pipeline stages (PD-1 gate)."
                );

            if (
                !string.Equals(
                    existing.StageKey,
                    targetStage.StageKey,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                if (
                    CrmDataExchangeWorkflowHelper.EvaluateOpportunityImportStageTransition(
                        row,
                        context,
                        existing,
                        oppPipeline,
                        targetStage,
                        effectiveContactId,
                        parsedAmount,
                        parsedCloseDate,
                        currentUser
                    ) is
                    { } workflowOutcome
                )
                {
                    return workflowOutcome;
                }

                var fromSort = oppPipeline
                    .Stages.FirstOrDefault(s => s.Id == existing.StageId)
                    ?.SortOrder
                    ?? 0;
                var transitionKind =
                    targetStage.SortOrder < fromSort
                        ? OpportunityStageTransitionKind.OverrideBackward
                    : targetStage.SortOrder - fromSort > 1
                        ? OpportunityStageTransitionKind.OverrideSkipForward
                    : OpportunityStageTransitionKind.AdjacentForward;
                var pipelineVersion = oppPipeline.Version > 0 ? oppPipeline.Version : 1;

                var history = new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = context.TenantId,
                    OpportunityId = existing.Id,
                    PipelineId = oppPipeline.Id,
                    PipelineVersion = pipelineVersion,
                    FromStageKey = existing.StageKey,
                    ToStageKey = targetStage.StageKey,
                    FromStageLabelEnSnapshot = existing.StageLabelEnSnapshot,
                    FromStageLabelArSnapshot = existing.StageLabelArSnapshot,
                    ToStageLabelEnSnapshot = targetStage.LabelEn,
                    ToStageLabelArSnapshot = targetStage.LabelAr,
                    FromStatus = existing.Status,
                    ToStatus = existing.Status,
                    TransitionKind = transitionKind,
                    UsedStageOverride =
                        transitionKind != OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Updated via Data Exchange Studio",
                    ActorUserId = context.ActorUserId,
                    OccurredAtUtc = utcNow,
                };
                existing.MoveStage(
                    targetStage.Id,
                    targetStage.StageKey,
                    targetStage.LabelEn,
                    targetStage.LabelAr,
                    pipelineVersion
                );
                await db.OpportunityStageHistory.AddAsync(history, context.CancellationToken);
            }
        }

        if (
            CrmDataExchangeHelpers.HasMappedField(context, "Title")
            && !string.IsNullOrWhiteSpace(title)
        )
            existing.Title = title;
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "EstimatedAmount")
            && parsedAmount.HasValue
        )
            existing.EstimatedAmount = parsedAmount.Value;
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "CurrencyCode")
            && !string.IsNullOrWhiteSpace(currency)
        )
            existing.CurrencyCode = currency;
        if (CrmDataExchangeHelpers.HasMappedField(context, "ExpectedCloseDate"))
            existing.TargetCloseDate = parsedCloseDate;
        if (CrmDataExchangeHelpers.HasMappedField(context, "DealKind") && parsedDealKind.HasValue)
            existing.DealKind = parsedDealKind.Value;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Account") && accountId.HasValue)
        {
            existing.AccountId = accountId;
            existing.CanonicalContactId = canonicalContactId;
        }
        if (CrmDataExchangeHelpers.HasMappedField(context, "Lead") && leadId.HasValue)
            existing.LeadId = leadId;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Rationale"))
            existing.DirectCreateRationale = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "Rationale"
            );
        if (CrmDataExchangeHelpers.HasMappedField(context, "CompetitorName"))
            existing.CompetitorName = CrmDataExchangeHelpers.GetValue(row.Values, "CompetitorName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "LossReasonCode"))
            existing.LossReasonCode = CrmDataExchangeHelpers.GetValue(row.Values, "LossReasonCode");
        if (CrmDataExchangeHelpers.HasMappedField(context, "PrimaryContactRole"))
            existing.PrimaryContactRole = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "PrimaryContactRole"
            );
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "SolutionFitConfirmed")
            && parsedSolutionFit.HasValue
        )
            existing.SolutionFitConfirmed = parsedSolutionFit.Value;
        if (CrmDataExchangeHelpers.HasMappedField(context, "DirectCreateSource"))
            existing.DirectCreateSource = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "DirectCreateSource"
            );

        existing.ModifiedAt = utcNow;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(
            row.RowNumber,
            true,
            existing.Id,
            false,
            row.ExternalKey,
            null,
            null,
            null
        );
    }
}

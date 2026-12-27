using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Entity creation and FieldMask update helpers for <see cref="CrmOpportunityImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmOpportunityImportUpsertHelper
{
    public static async Task<DataExchangeRowOutcome> TryCreateOpportunityAsync(
        CRMDbContext db,
        IFeatureChecker? featureChecker,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        CrmPipeline defaultPipeline,
        List<CrmPipeline> tenantPipelines,
        Dictionary<Guid, CrmOpportunity> existingById,
        Dictionary<string, CrmOpportunity> existingByTitle,
        string effectiveTitle,
        Guid? accountId,
        Guid? leadId,
        Guid? canonicalContactId,
        DealKind? parsedDealKind,
        decimal? parsedAmount,
        string? currency,
        DateTime? parsedCloseDate,
        bool? parsedSolutionFit,
        DateTime utcNow
    )
    {
        var requestedStageKey = CrmDataExchangeHelpers.GetValue(row.Values, "StageKey")
            ?? "default.discovery";
        var targetPipeline = defaultPipeline;
        var stage = defaultPipeline.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase)
        );
        if (stage is null)
        {
            foreach (
                var customPipeline in tenantPipelines
                    .Where(p => p.Id != defaultPipeline.Id && p.IsActive)
                    .OrderByDescending(p => p.IsDefault)
                    .ThenBy(p => p.CreatedAt)
            )
            {
                var candidateStage = customPipeline.Stages.FirstOrDefault(s =>
                    string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase)
                );
                if (candidateStage is not null)
                {
                    targetPipeline = customPipeline;
                    stage = candidateStage;
                    break;
                }
            }
        }

        if (stage is null)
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

        if (
            targetPipeline.Id != defaultPipeline.Id
            && featureChecker is not null
            && !await featureChecker.IsEnabledAsync(
                context.TenantId,
                "CRM.Pipelines.Custom",
                context.CancellationToken
            )
        )
        {
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "CRM_CUSTOM_PIPELINE_DISABLED",
                "StageKey",
                "Custom pipelines feature (CRM.Pipelines.Custom) is disabled for this tenant."
            );
        }

        if (stage.IsTerminalOutcome())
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

        var pipelineProposalSort = targetPipeline
            .Stages.FirstOrDefault(s =>
                s.StageKey.Equals("default.proposal", StringComparison.OrdinalIgnoreCase)
                || s.StageKey.EndsWith(".proposal", StringComparison.OrdinalIgnoreCase)
            )
            ?.SortOrder;

        if (stage.RequiresVerifiedContact(pipelineProposalSort) && !canonicalContactId.HasValue)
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

        var pipelineVersion = targetPipeline.Version > 0 ? targetPipeline.Version : 1;
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = context.TenantId,
            Title = effectiveTitle,
            LeadId = leadId,
            AccountId = accountId,
            CanonicalContactId = canonicalContactId,
            PipelineId = targetPipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = pipelineVersion,
            OwnerUserId = context.ActorUserId,
            DealKind = parsedDealKind ?? DealKind.NewBusiness,
            EstimatedAmount = parsedAmount ?? 0m,
            CurrencyCode = string.IsNullOrWhiteSpace(currency) ? "SAR" : currency,
            TargetCloseDate = parsedCloseDate,
            Status = OpportunityStatus.Open,
            CompetitorName = CrmDataExchangeHelpers.GetValue(row.Values, "CompetitorName"),
            LossReasonCode = CrmDataExchangeHelpers.GetValue(row.Values, "LossReasonCode"),
            PrimaryContactRole = CrmDataExchangeHelpers.GetValue(row.Values, "PrimaryContactRole"),
            SolutionFitConfirmed = parsedSolutionFit ?? false,
            DirectCreateSource = CrmDataExchangeHelpers.GetValue(row.Values, "DirectCreateSource")
                ?? "DataExchange",
            DirectCreateRationale = CrmDataExchangeHelpers.GetValue(row.Values, "Rationale"),
            CreatedBy = context.ActorUserId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = context.TenantId,
            OpportunityId = oppId,
            PipelineId = targetPipeline.Id,
            PipelineVersion = pipelineVersion,
            ToStageKey = stage.StageKey,
            ToStageLabelEnSnapshot = stage.LabelEn,
            ToStageLabelArSnapshot = stage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            ActorUserId = context.ActorUserId,
            OccurredAtUtc = utcNow,
        };

        await db.Opportunities.AddAsync(opp, context.CancellationToken);
        await db.OpportunityStageHistory.AddAsync(history, context.CancellationToken);
        existingById[opp.Id] = opp;
        existingByTitle[effectiveTitle] = opp;
        return new DataExchangeRowOutcome(
            row.RowNumber,
            true,
            opp.Id,
            true,
            row.ExternalKey,
            null,
            null,
            null
        );
    }
}

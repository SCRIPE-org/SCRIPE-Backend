using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Entity creation and FieldMask update helpers for <see cref="CrmOpportunityImportChunkExecutor"/>.
/// </summary>
internal static class CrmOpportunityImportUpsertHelper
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
        Guid? partyId,
        DealKind? parsedDealKind,
        decimal? parsedAmount,
        string? currency,
        DateTime? parsedCloseDate,
        bool? parsedSolutionFit,
        DateTime utcNow
    )
    {
        var requestedStageKey = CrmDataExchangeHelpers.GetValue(row.Values, "StageKey") ?? "default.discovery";
        var targetPipeline = defaultPipeline;
        var stage = defaultPipeline.Stages.FirstOrDefault(s => string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase));
        if (stage is null)
        {
            foreach (var customPipeline in tenantPipelines
                .Where(p => p.Id != defaultPipeline.Id && p.IsActive)
                .OrderByDescending(p => p.IsDefault)
                .ThenBy(p => p.CreatedAt))
            {
                var candidateStage = customPipeline.Stages.FirstOrDefault(s =>
                    string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase));
                if (candidateStage is not null)
                {
                    targetPipeline = customPipeline;
                    stage = candidateStage;
                    break;
                }
            }
        }

        if (stage is null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_STAGE_KEY", "StageKey", $"Pipeline stage '{requestedStageKey}' was not found.");

        if (targetPipeline.Id != defaultPipeline.Id
            && featureChecker is not null
            && !await featureChecker.IsEnabledAsync(context.TenantId, "CRM.Pipelines.Custom", context.CancellationToken))
        {
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_CUSTOM_PIPELINE_DISABLED", "StageKey", "Custom pipelines feature (CRM.Pipelines.Custom) is disabled for this tenant.");
        }

        if (stage.IsTerminalOutcome())
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "StageKey", "Closed Won/Lost terminal stages cannot be set via bulk import.");

        var pipelineProposalSort = targetPipeline.Stages
            .FirstOrDefault(s => s.StageKey.Equals("default.proposal", StringComparison.OrdinalIgnoreCase) || s.StageKey.EndsWith(".proposal", StringComparison.OrdinalIgnoreCase))
            ?.SortOrder;

        if (stage.RequiresVerifiedParty(pipelineProposalSort) && !partyId.HasValue)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_OPPORTUNITY_PARTY_REQUIRED", "Account", "A verified Account must be linked before Proposal or later pipeline stages (PD-1 gate).");

        var pipelineVersion = targetPipeline.Version > 0 ? targetPipeline.Version : 1;
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = context.TenantId,
            Title = effectiveTitle,
            LeadId = leadId,
            AccountId = accountId,
            PartyId = partyId,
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
            DirectCreateSource = CrmDataExchangeHelpers.GetValue(row.Values, "DirectCreateSource") ?? "DataExchange",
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
        return new DataExchangeRowOutcome(row.RowNumber, true, opp.Id, true, row.ExternalKey, null, null, null);
    }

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
        Guid? partyId,
        DealKind? parsedDealKind,
        decimal? parsedAmount,
        string? currency,
        DateTime? parsedCloseDate,
        bool? parsedSolutionFit,
        DateTime utcNow
    )
    {
        Guid? effectivePartyId = (CrmDataExchangeHelpers.HasMappedField(context, "Account") && accountId.HasValue) ? partyId : existing.PartyId;

        if (CrmDataExchangeHelpers.HasMappedField(context, "StageKey") && CrmDataExchangeHelpers.GetValue(row.Values, "StageKey") is { } requestedStageKey)
        {
            if (existing.IsClosed)
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_OPPORTUNITY_CLOSED_LOCKED", "StageKey", "Closed opportunities cannot change stages via bulk import; reopen the opportunity first.");

            var oppPipeline = pipelinesById.GetValueOrDefault(existing.PipelineId, defaultPipeline);
            var targetStage = oppPipeline.Stages.FirstOrDefault(s => string.Equals(s.StageKey, requestedStageKey, StringComparison.OrdinalIgnoreCase));
            if (targetStage is null)
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_STAGE_KEY", "StageKey", $"Pipeline stage '{requestedStageKey}' was not found.");

            if (targetStage.IsTerminalOutcome())
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "StageKey", "Closed Won/Lost terminal stages cannot be set via bulk import.");

            var targetProposalSort = oppPipeline.Stages
                .FirstOrDefault(s => s.StageKey.Equals("default.proposal", StringComparison.OrdinalIgnoreCase) || s.StageKey.EndsWith(".proposal", StringComparison.OrdinalIgnoreCase))
                ?.SortOrder;

            if (targetStage.RequiresVerifiedParty(targetProposalSort) && !effectivePartyId.HasValue)
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CRM_OPPORTUNITY_PARTY_REQUIRED", "Account", "A verified Account must be linked before Proposal or later pipeline stages (PD-1 gate).");

            if (!string.Equals(existing.StageKey, targetStage.StageKey, StringComparison.OrdinalIgnoreCase))
            {
                var fromSort = oppPipeline.Stages.FirstOrDefault(s => s.Id == existing.StageId)?.SortOrder ?? 0;
                var transitionKind = targetStage.SortOrder < fromSort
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
                    UsedStageOverride = transitionKind != OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Updated via Data Exchange Studio",
                    ActorUserId = context.ActorUserId,
                    OccurredAtUtc = utcNow,
                };
                existing.MoveStage(targetStage.Id, targetStage.StageKey, targetStage.LabelEn, targetStage.LabelAr, pipelineVersion);
                await db.OpportunityStageHistory.AddAsync(history, context.CancellationToken);
            }
        }

        if (CrmDataExchangeHelpers.HasMappedField(context, "Title") && !string.IsNullOrWhiteSpace(title)) existing.Title = title;
        if (CrmDataExchangeHelpers.HasMappedField(context, "EstimatedAmount") && parsedAmount.HasValue) existing.EstimatedAmount = parsedAmount.Value;
        if (CrmDataExchangeHelpers.HasMappedField(context, "CurrencyCode") && !string.IsNullOrWhiteSpace(currency)) existing.CurrencyCode = currency;
        if (CrmDataExchangeHelpers.HasMappedField(context, "ExpectedCloseDate")) existing.TargetCloseDate = parsedCloseDate;
        if (CrmDataExchangeHelpers.HasMappedField(context, "DealKind") && parsedDealKind.HasValue) existing.DealKind = parsedDealKind.Value;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Account") && accountId.HasValue)
        {
            existing.AccountId = accountId;
            existing.PartyId = partyId;
        }
        if (CrmDataExchangeHelpers.HasMappedField(context, "Lead") && leadId.HasValue) existing.LeadId = leadId;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Rationale")) existing.DirectCreateRationale = CrmDataExchangeHelpers.GetValue(row.Values, "Rationale");
        if (CrmDataExchangeHelpers.HasMappedField(context, "CompetitorName")) existing.CompetitorName = CrmDataExchangeHelpers.GetValue(row.Values, "CompetitorName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "LossReasonCode")) existing.LossReasonCode = CrmDataExchangeHelpers.GetValue(row.Values, "LossReasonCode");
        if (CrmDataExchangeHelpers.HasMappedField(context, "PrimaryContactRole")) existing.PrimaryContactRole = CrmDataExchangeHelpers.GetValue(row.Values, "PrimaryContactRole");
        if (CrmDataExchangeHelpers.HasMappedField(context, "SolutionFitConfirmed") && parsedSolutionFit.HasValue) existing.SolutionFitConfirmed = parsedSolutionFit.Value;
        if (CrmDataExchangeHelpers.HasMappedField(context, "DirectCreateSource")) existing.DirectCreateSource = CrmDataExchangeHelpers.GetValue(row.Values, "DirectCreateSource");

        existing.ModifiedAt = utcNow;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null);
    }
}

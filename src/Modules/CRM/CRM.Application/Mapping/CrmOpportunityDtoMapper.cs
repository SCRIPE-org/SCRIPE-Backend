using Core.Application.Abstractions;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Centralized mapper for Opportunity and StageHistory entities to DTOs.
/// </summary>
public static class CrmOpportunityDtoMapper
{
    public static CrmOpportunityDto MapToDto(
        CrmOpportunity opportunity,
        HashSet<string> restrictedFields,
        IIdEncryptionService idEncryption,
        bool isReplay = false
    )
    {
        var maskedFieldKeys = new List<string>();

        var estimatedAmount = (decimal?)opportunity.EstimatedAmount;
        if (
            restrictedFields.Contains("estimatedAmount", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("amount", StringComparer.OrdinalIgnoreCase)
        )
        {
            estimatedAmount = null;
            maskedFieldKeys.Add("estimatedAmount");
        }

        var closeNotes = opportunity.CloseNotes;
        if (
            restrictedFields.Contains("closeNotes", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("notes", StringComparer.OrdinalIgnoreCase)
        )
        {
            closeNotes = null;
            maskedFieldKeys.Add("closeNotes");
        }

        var approvalEvidenceRef = opportunity.ApprovalEvidenceRef;
        if (
            restrictedFields.Contains("approvalEvidenceRef", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("evidence", StringComparer.OrdinalIgnoreCase)
        )
        {
            approvalEvidenceRef = null;
            maskedFieldKeys.Add("approvalEvidenceRef");
        }

        var model = opportunity.ToModel(idEncryption);

        return new CrmOpportunityDto(
            Id: model.Id,
            Title: model.Title,
            LeadId: model.LeadId,
            AccountId: model.AccountId,
            PartyId: model.PartyId,
            PipelineId: model.PipelineId,
            StageId: model.StageId,
            StageKey: model.StageKey,
            StageLabelEnSnapshot: model.StageLabelEnSnapshot,
            StageLabelArSnapshot: model.StageLabelArSnapshot,
            PipelineVersionSnapshot: model.PipelineVersionSnapshot,
            LastActiveStageKey: model.LastActiveStageKey,
            OwnerUserId: model.OwnerUserId,
            OwnerTeamId: model.OwnerTeamId,
            DealKind: opportunity.DealKind,
            HqOutcomeKind: opportunity.HqOutcomeKind,
            TargetExistingTenantId: model.TargetExistingTenantId,
            EstimatedAmount: estimatedAmount,
            CurrencyCode: model.CurrencyCode,
            TargetCloseDate: opportunity.TargetCloseDate,
            Status: opportunity.Status,
            StatusName: model.StatusName,
            LossReasonCode: model.LossReasonCode,
            CompetitorName: model.CompetitorName,
            CloseNotes: closeNotes,
            ApprovalEvidenceRef: approvalEvidenceRef,
            ClosedAtUtc: opportunity.ClosedAtUtc,
            ClosedByUserId: model.ClosedByUserId,
            DirectCreateSource: model.DirectCreateSource,
            DirectCreateRationale: model.DirectCreateRationale,
            ExitChecklistJson: model.ExitChecklistJson,
            CreatedAt: opportunity.CreatedAt,
            RowVersion: model.RowVersion,
            MaskedFieldKeys: maskedFieldKeys,
            IsReplay: isReplay,
            PrimaryContactRole: model.PrimaryContactRole,
            SolutionFitConfirmed: model.SolutionFitConfirmed
        );
    }

    public static CrmOpportunityStageHistoryDto MapStageHistory(
        CrmOpportunityStageHistory history,
        IIdEncryptionService idEncryption
    )
    {
        return new CrmOpportunityStageHistoryDto(
            Id: idEncryption.Encrypt(history.Id),
            OpportunityId: idEncryption.Encrypt(history.OpportunityId),
            PipelineId: idEncryption.Encrypt(history.PipelineId),
            PipelineVersion: history.PipelineVersion,
            FromStageKey: history.FromStageKey,
            ToStageKey: history.ToStageKey,
            FromStageLabelEnSnapshot: history.FromStageLabelEnSnapshot,
            FromStageLabelArSnapshot: history.FromStageLabelArSnapshot,
            ToStageLabelEnSnapshot: history.ToStageLabelEnSnapshot,
            ToStageLabelArSnapshot: history.ToStageLabelArSnapshot,
            FromStatus: history.FromStatus,
            ToStatus: history.ToStatus,
            TransitionKind: history.TransitionKind,
            UsedStageOverride: history.UsedStageOverride,
            Reason: history.Reason,
            ActorUserId: idEncryption.Encrypt(history.ActorUserId),
            OccurredAtUtc: history.OccurredAtUtc
        );
    }
}

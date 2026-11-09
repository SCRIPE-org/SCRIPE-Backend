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

        var encryptedId = idEncryption.Encrypt(opportunity.Id);
        var encryptedLeadId = opportunity.LeadId.HasValue
            ? idEncryption.Encrypt(opportunity.LeadId.Value)
            : null;
        var encryptedAccountId = opportunity.AccountId.HasValue
            ? idEncryption.Encrypt(opportunity.AccountId.Value)
            : null;
        var encryptedPartyId = opportunity.PartyId.HasValue
            ? idEncryption.Encrypt(opportunity.PartyId.Value)
            : null;
        var encryptedPipelineId = idEncryption.Encrypt(opportunity.PipelineId);
        var encryptedStageId = idEncryption.Encrypt(opportunity.StageId);
        var encryptedOwnerUserId = opportunity.OwnerUserId.HasValue
            ? idEncryption.Encrypt(opportunity.OwnerUserId.Value)
            : null;
        var encryptedOwnerTeamId = opportunity.OwnerTeamId.HasValue
            ? idEncryption.Encrypt(opportunity.OwnerTeamId.Value)
            : null;
        var encryptedTargetExistingTenantId = opportunity.TargetExistingTenantId.HasValue
            ? idEncryption.Encrypt(opportunity.TargetExistingTenantId.Value)
            : null;
        var encryptedClosedByUserId = opportunity.ClosedByUserId.HasValue
            ? idEncryption.Encrypt(opportunity.ClosedByUserId.Value)
            : null;

        var rowVersionBase64 =
            opportunity.RowVersion != null
                ? Convert.ToBase64String(opportunity.RowVersion)
                : string.Empty;

        return new CrmOpportunityDto(
            Id: encryptedId,
            Title: opportunity.Title,
            LeadId: encryptedLeadId,
            AccountId: encryptedAccountId,
            PartyId: encryptedPartyId,
            PipelineId: encryptedPipelineId,
            StageId: encryptedStageId,
            StageKey: opportunity.StageKey,
            StageLabelEnSnapshot: opportunity.StageLabelEnSnapshot,
            StageLabelArSnapshot: opportunity.StageLabelArSnapshot,
            PipelineVersionSnapshot: opportunity.PipelineVersionSnapshot,
            LastActiveStageKey: opportunity.LastActiveStageKey,
            OwnerUserId: encryptedOwnerUserId,
            OwnerTeamId: encryptedOwnerTeamId,
            DealKind: opportunity.DealKind,
            HqOutcomeKind: opportunity.HqOutcomeKind,
            TargetExistingTenantId: encryptedTargetExistingTenantId,
            EstimatedAmount: estimatedAmount,
            CurrencyCode: opportunity.CurrencyCode,
            TargetCloseDate: opportunity.TargetCloseDate,
            Status: opportunity.Status,
            StatusName: opportunity.Status.ToString(),
            LossReasonCode: opportunity.LossReasonCode,
            CompetitorName: opportunity.CompetitorName,
            CloseNotes: closeNotes,
            ApprovalEvidenceRef: approvalEvidenceRef,
            ClosedAtUtc: opportunity.ClosedAtUtc,
            ClosedByUserId: encryptedClosedByUserId,
            DirectCreateSource: opportunity.DirectCreateSource,
            DirectCreateRationale: opportunity.DirectCreateRationale,
            ExitChecklistJson: opportunity.ExitChecklistJson,
            CreatedAt: opportunity.CreatedAt,
            RowVersion: rowVersionBase64,
            MaskedFieldKeys: maskedFieldKeys,
            IsReplay: isReplay,
            PrimaryContactRole: opportunity.PrimaryContactRole,
            SolutionFitConfirmed: opportunity.SolutionFitConfirmed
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

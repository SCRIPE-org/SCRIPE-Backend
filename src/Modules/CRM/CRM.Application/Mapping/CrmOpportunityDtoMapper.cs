using AstraFlow.Mapper;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Centralized mapper for Opportunity and StageHistory entities to DTOs
/// via AstraFlow 2.4.7 compile-time <see cref="ToDtoProjection"/> and <see cref="ToStageHistoryProjection"/>.
/// </summary>
public static partial class CrmOpportunityDtoMapper
{
    /// <summary>
    /// Maps a <see cref="CrmOpportunityDtoModel"/> to a <see cref="CrmOpportunityDtoProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmOpportunityDtoProjection ToDtoProjection(
        this CrmOpportunityDtoModel model
    );

    /// <summary>
    /// Maps a <see cref="CrmOpportunityStageHistoryModel"/> to a <see cref="CrmOpportunityStageHistoryProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CrmOpportunityStageHistoryProjection ToStageHistoryProjection(
        this CrmOpportunityStageHistoryModel model
    );

    /// <summary>Identity converter for <see cref="CRM.Domain.Enums.DealKind"/> properties.</summary>
    public static CRM.Domain.Enums.DealKind IdentityDealKind(CRM.Domain.Enums.DealKind value) =>
        value;

    /// <summary>Identity converter for nullable <see cref="CRM.Domain.Enums.HqOutcomeKind"/> properties.</summary>
    public static CRM.Domain.Enums.HqOutcomeKind? IdentityHqOutcomeKind(
        CRM.Domain.Enums.HqOutcomeKind? value
    ) => value;

    /// <summary>Identity converter for nullable <see cref="decimal"/> properties.</summary>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>Identity converter for <see cref="OpportunityStatus"/> properties.</summary>
    public static OpportunityStatus IdentityOpportunityStatus(OpportunityStatus value) => value;

    /// <summary>Identity converter for <see cref="OpportunityStageTransitionKind"/> properties.</summary>
    public static OpportunityStageTransitionKind IdentityTransitionKind(
        OpportunityStageTransitionKind value
    ) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for read-only string list properties.</summary>
    public static IReadOnlyList<string> IdentityStringList(IReadOnlyList<string> value) => value;

    public static CrmOpportunityDto MapToDto(
        CrmOpportunity opportunity,
        HashSet<string> restrictedFields,
        IIdEncryptionService idEncryption,
        bool isReplay = false,
        CRM.Application.Common.CrmRecordDisplayNames? displayNames = null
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

        var baseModel = opportunity.ToModel(idEncryption);
        var (discountPercent, nextStepSummary) =
            CRM.Application.Common.CrmDisplayNameResolutionHelper.ExtractOpportunityChecklistFields(
                opportunity.ExitChecklistJson
            );
        if (
            restrictedFields.Contains("discountPercent", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("amount", StringComparer.OrdinalIgnoreCase)
        )
        {
            discountPercent = null;
            maskedFieldKeys.Add("discountPercent");
        }

        var dto = new CrmOpportunityDtoModel
        {
            Id = baseModel.Id,
            Title = baseModel.Title,
            LeadId = baseModel.LeadId,
            AccountId = baseModel.AccountId,
            CanonicalContactId = baseModel.CanonicalContactId,
            PipelineId = baseModel.PipelineId,
            StageId = baseModel.StageId,
            StageKey = baseModel.StageKey,
            StageLabelEnSnapshot = baseModel.StageLabelEnSnapshot,
            StageLabelArSnapshot = baseModel.StageLabelArSnapshot,
            PipelineVersionSnapshot = baseModel.PipelineVersionSnapshot,
            LastActiveStageKey = baseModel.LastActiveStageKey,
            OwnerUserId = baseModel.OwnerUserId,
            OwnerTeamId = baseModel.OwnerTeamId,
            DealKind = opportunity.DealKind,
            HqOutcomeKind = opportunity.HqOutcomeKind,
            TargetExistingTenantId = baseModel.TargetExistingTenantId,
            EstimatedAmount = estimatedAmount,
            CurrencyCode = baseModel.CurrencyCode,
            TargetCloseDate =
                opportunity.TargetCloseDate.HasValue
                && opportunity.TargetCloseDate.Value.Year > 1900
                    ? opportunity.TargetCloseDate
                    : null,
            Status = opportunity.Status,
            StatusName = baseModel.StatusName,
            LossReasonCode = baseModel.LossReasonCode,
            CompetitorName = baseModel.CompetitorName,
            CloseNotes = closeNotes,
            ApprovalEvidenceRef = approvalEvidenceRef,
            ClosedAtUtc = opportunity.ClosedAtUtc,
            ClosedByUserId = baseModel.ClosedByUserId,
            DirectCreateSource = baseModel.DirectCreateSource,
            DirectCreateRationale = baseModel.DirectCreateRationale,
            ExitChecklistJson = baseModel.ExitChecklistJson,
            CreatedAt = opportunity.CreatedAt,
            RowVersion = baseModel.RowVersion,
            MaskedFieldKeys = maskedFieldKeys,
            IsReplay = isReplay,
            PrimaryContactRole = baseModel.PrimaryContactRole,
            SolutionFitConfirmed = baseModel.SolutionFitConfirmed,
            CanonicalContactDisplayName = displayNames?.CanonicalContactDisplayName,
            AccountDisplayName = displayNames?.AccountDisplayName,
            PrimaryContactName = displayNames?.PrimaryContactName,
            OwnerDisplayName = displayNames?.OwnerDisplayName,
            EnteredStageAtUtc = opportunity.ModifiedAt ?? opportunity.CreatedAt,
            DiscountPercent = discountPercent,
            NextStepSummary = nextStepSummary,
        }.ToDtoProjection();

        return new CrmOpportunityDto(
            Id: dto.Id,
            Title: dto.Title,
            LeadId: dto.LeadId,
            AccountId: dto.AccountId,
            CanonicalContactId: dto.CanonicalContactId,
            PipelineId: dto.PipelineId,
            StageId: dto.StageId,
            StageKey: dto.StageKey,
            StageLabelEnSnapshot: dto.StageLabelEnSnapshot,
            StageLabelArSnapshot: dto.StageLabelArSnapshot,
            PipelineVersionSnapshot: dto.PipelineVersionSnapshot,
            LastActiveStageKey: dto.LastActiveStageKey,
            OwnerUserId: dto.OwnerUserId,
            OwnerTeamId: dto.OwnerTeamId,
            DealKind: dto.DealKind,
            HqOutcomeKind: dto.HqOutcomeKind,
            TargetExistingTenantId: dto.TargetExistingTenantId,
            EstimatedAmount: dto.EstimatedAmount,
            CurrencyCode: dto.CurrencyCode,
            TargetCloseDate: dto.TargetCloseDate,
            Status: dto.Status,
            StatusName: dto.StatusName,
            LossReasonCode: dto.LossReasonCode,
            CompetitorName: dto.CompetitorName,
            CloseNotes: dto.CloseNotes,
            ApprovalEvidenceRef: dto.ApprovalEvidenceRef,
            ClosedAtUtc: dto.ClosedAtUtc,
            ClosedByUserId: dto.ClosedByUserId,
            DirectCreateSource: dto.DirectCreateSource,
            DirectCreateRationale: dto.DirectCreateRationale,
            ExitChecklistJson: dto.ExitChecklistJson,
            CreatedAt: dto.CreatedAt,
            RowVersion: dto.RowVersion,
            MaskedFieldKeys: dto.MaskedFieldKeys,
            IsReplay: dto.IsReplay,
            PrimaryContactRole: dto.PrimaryContactRole,
            SolutionFitConfirmed: dto.SolutionFitConfirmed,
            CanonicalContactDisplayName: dto.CanonicalContactDisplayName,
            AccountDisplayName: dto.AccountDisplayName,
            PrimaryContactName: dto.PrimaryContactName,
            OwnerDisplayName: dto.OwnerDisplayName,
            EnteredStageAtUtc: dto.EnteredStageAtUtc,
            DiscountPercent: dto.DiscountPercent,
            NextStepSummary: dto.NextStepSummary
        );
    }

    public static CrmOpportunityStageHistoryDto MapStageHistory(
        CrmOpportunityStageHistory history,
        IIdEncryptionService idEncryption
    )
    {
        var dto = new CrmOpportunityStageHistoryModel
        {
            Id = idEncryption.Encrypt(history.Id),
            OpportunityId = idEncryption.Encrypt(history.OpportunityId),
            PipelineId = idEncryption.Encrypt(history.PipelineId),
            PipelineVersion = history.PipelineVersion,
            FromStageKey = history.FromStageKey,
            ToStageKey = history.ToStageKey,
            FromStageLabelEnSnapshot = history.FromStageLabelEnSnapshot,
            FromStageLabelArSnapshot = history.FromStageLabelArSnapshot,
            ToStageLabelEnSnapshot = history.ToStageLabelEnSnapshot,
            ToStageLabelArSnapshot = history.ToStageLabelArSnapshot,
            FromStatus = history.FromStatus,
            ToStatus = history.ToStatus,
            TransitionKind = history.TransitionKind,
            UsedStageOverride = history.UsedStageOverride,
            Reason = history.Reason,
            ActorUserId = idEncryption.Encrypt(history.ActorUserId),
            OccurredAtUtc = history.OccurredAtUtc,
        }.ToStageHistoryProjection();

        return new CrmOpportunityStageHistoryDto(
            Id: dto.Id,
            OpportunityId: dto.OpportunityId,
            PipelineId: dto.PipelineId,
            PipelineVersion: dto.PipelineVersion,
            FromStageKey: dto.FromStageKey,
            ToStageKey: dto.ToStageKey,
            FromStageLabelEnSnapshot: dto.FromStageLabelEnSnapshot,
            FromStageLabelArSnapshot: dto.FromStageLabelArSnapshot,
            ToStageLabelEnSnapshot: dto.ToStageLabelEnSnapshot,
            ToStageLabelArSnapshot: dto.ToStageLabelArSnapshot,
            FromStatus: dto.FromStatus,
            ToStatus: dto.ToStatus,
            TransitionKind: dto.TransitionKind,
            UsedStageOverride: dto.UsedStageOverride,
            Reason: dto.Reason,
            ActorUserId: dto.ActorUserId,
            OccurredAtUtc: dto.OccurredAtUtc
        );
    }
}

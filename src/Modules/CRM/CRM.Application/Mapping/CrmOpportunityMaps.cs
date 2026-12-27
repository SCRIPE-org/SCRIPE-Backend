using AstraFlow.Mapper;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for CRM Opportunity models using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class CrmOpportunityMaps
{
    /// <summary>
    /// Maps a <see cref="CrmOpportunityModel"/> to an <see cref="OpportunityResponse"/>.
    /// Supports extension method invocation: <c>model.ToResponse()</c> or method group <c>CrmOpportunityMaps.ToResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial OpportunityResponse ToResponse(this CrmOpportunityModel model);

    /// <summary>
    /// Maps a <see cref="CrmOpportunityModel"/> to a compact <see cref="OpportunityListResponse"/>.
    /// Supports extension method invocation: <c>model.ToListResponse()</c> or method group <c>CrmOpportunityMaps.ToListResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial OpportunityListResponse ToListResponse(this CrmOpportunityModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="CrmOpportunity"/> into <see cref="CrmOpportunityModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static CrmOpportunityModel ToModel(
        this CrmOpportunity opportunity,
        IIdEncryptionService idEncryption
    )
    {
        if (opportunity is null)
            throw new ArgumentNullException(nameof(opportunity));

        return new CrmOpportunityModel
        {
            Id = idEncryption.Encrypt(opportunity.Id),
            Title = opportunity.Title,
            LeadId = opportunity.LeadId.HasValue
                ? idEncryption.Encrypt(opportunity.LeadId.Value)
                : null,
            AccountId = opportunity.AccountId.HasValue
                ? idEncryption.Encrypt(opportunity.AccountId.Value)
                : null,
            CanonicalContactId = opportunity.CanonicalContactId.HasValue
                ? idEncryption.Encrypt(opportunity.CanonicalContactId.Value)
                : null,
            PipelineId = idEncryption.Encrypt(opportunity.PipelineId),
            StageId = idEncryption.Encrypt(opportunity.StageId),
            StageKey = opportunity.StageKey,
            StageLabelEnSnapshot = opportunity.StageLabelEnSnapshot,
            StageLabelArSnapshot = opportunity.StageLabelArSnapshot,
            PipelineVersionSnapshot = opportunity.PipelineVersionSnapshot,
            LastActiveStageKey = opportunity.LastActiveStageKey,
            OwnerUserId = opportunity.OwnerUserId.HasValue
                ? idEncryption.Encrypt(opportunity.OwnerUserId.Value)
                : null,
            OwnerTeamId = opportunity.OwnerTeamId.HasValue
                ? idEncryption.Encrypt(opportunity.OwnerTeamId.Value)
                : null,
            DealKind = opportunity.DealKind.ToString(),
            HqOutcomeKind = opportunity.HqOutcomeKind?.ToString(),
            TargetExistingTenantId = opportunity.TargetExistingTenantId.HasValue
                ? idEncryption.Encrypt(opportunity.TargetExistingTenantId.Value)
                : null,
            EstimatedAmount = opportunity.EstimatedAmount,
            CurrencyCode = opportunity.CurrencyCode ?? "SAR",
            Status = opportunity.Status.ToString(),
            StatusName = opportunity.Status.ToString(),
            LossReasonCode = opportunity.LossReasonCode,
            CompetitorName = opportunity.CompetitorName,
            CloseNotes = opportunity.CloseNotes,
            ApprovalEvidenceRef = opportunity.ApprovalEvidenceRef,
            ClosedByUserId = opportunity.ClosedByUserId.HasValue
                ? idEncryption.Encrypt(opportunity.ClosedByUserId.Value)
                : null,
            DirectCreateSource = opportunity.DirectCreateSource,
            DirectCreateRationale = opportunity.DirectCreateRationale,
            ExitChecklistJson = opportunity.ExitChecklistJson,
            RowVersion =
                opportunity.RowVersion != null
                    ? Convert.ToBase64String(opportunity.RowVersion)
                    : string.Empty,
            PrimaryContactRole = opportunity.PrimaryContactRole,
            SolutionFitConfirmed = opportunity.SolutionFitConfirmed,
        };
    }

    /// <summary>
    /// Maps a <see cref="CrmOpportunity"/> directly to an <see cref="OpportunityResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static OpportunityResponse ToOpportunityResponse(
        this CrmOpportunity opportunity,
        IIdEncryptionService idEncryption
    ) => opportunity.ToModel(idEncryption).ToResponse();

    /// <summary>
    /// Maps a <see cref="CrmOpportunity"/> directly to an <see cref="OpportunityListResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static OpportunityListResponse ToOpportunityListResponse(
        this CrmOpportunity opportunity,
        IIdEncryptionService idEncryption
    ) => opportunity.ToModel(idEncryption).ToListResponse();
}

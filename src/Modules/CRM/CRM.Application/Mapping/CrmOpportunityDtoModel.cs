using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Flat operational opportunity model structured for zero-allocation compile-time projection to <see cref="DTOs.Opportunities.CrmOpportunityDto"/> via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CrmOpportunityDtoModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? LeadId { get; set; }
    public string? AccountId { get; set; }
    public string? CanonicalContactId { get; set; }
    public string PipelineId { get; set; } = string.Empty;
    public string StageId { get; set; } = string.Empty;
    public string StageKey { get; set; } = string.Empty;
    public string StageLabelEnSnapshot { get; set; } = string.Empty;
    public string? StageLabelArSnapshot { get; set; }
    public int PipelineVersionSnapshot { get; set; }
    public string? LastActiveStageKey { get; set; }
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }
    public CRM.Domain.Enums.DealKind DealKind { get; set; }
    public CRM.Domain.Enums.HqOutcomeKind? HqOutcomeKind { get; set; }
    public string? TargetExistingTenantId { get; set; }
    public decimal? EstimatedAmount { get; set; }
    public string CurrencyCode { get; set; } = "SAR";
    public DateTime? TargetCloseDate { get; set; }
    public OpportunityStatus Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string? LossReasonCode { get; set; }
    public string? CompetitorName { get; set; }
    public string? CloseNotes { get; set; }
    public string? ApprovalEvidenceRef { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public string? ClosedByUserId { get; set; }
    public string? DirectCreateSource { get; set; }
    public string? DirectCreateRationale { get; set; }
    public string? ExitChecklistJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public IReadOnlyList<string> MaskedFieldKeys { get; set; } = [];
    public bool IsReplay { get; set; }
    public string? PrimaryContactRole { get; set; }
    public bool SolutionFitConfirmed { get; set; }
    public string? CanonicalContactDisplayName { get; set; }
    public string? AccountDisplayName { get; set; }
    public string? PrimaryContactName { get; set; }
    public string? OwnerDisplayName { get; set; }
    public DateTime? EnteredStageAtUtc { get; set; }
    public decimal? DiscountPercent { get; set; }
    public string? NextStepSummary { get; set; }
}

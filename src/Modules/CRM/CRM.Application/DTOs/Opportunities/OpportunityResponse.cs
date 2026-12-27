using AstraFlow.Security;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Detailed API response for CRM Opportunity queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class OpportunityResponse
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
    public string DealKind { get; set; } = string.Empty;
    public string? HqOutcomeKind { get; set; }
    public string? TargetExistingTenantId { get; set; }
    public decimal EstimatedAmount { get; set; }
    public string CurrencyCode { get; set; } = "SAR";
    public string Status { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string? LossReasonCode { get; set; }
    public string? CompetitorName { get; set; }

    [AstraSensitive]
    public string? CloseNotes { get; set; }

    [AstraSensitive]
    public string? ApprovalEvidenceRef { get; set; }

    public string? ClosedByUserId { get; set; }
    public string? DirectCreateSource { get; set; }
    public string? DirectCreateRationale { get; set; }
    public string? ExitChecklistJson { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public string? PrimaryContactRole { get; set; }
    public bool SolutionFitConfirmed { get; set; }
}

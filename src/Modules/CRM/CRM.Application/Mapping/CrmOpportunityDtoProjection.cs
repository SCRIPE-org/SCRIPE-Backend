using AstraFlow.Mapper;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated projection for <see cref="DTOs.Opportunities.CrmOpportunityDto"/>.
/// </summary>
public class CrmOpportunityDtoProjection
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

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityDealKind)
    )]
    public CRM.Domain.Enums.DealKind DealKind { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityHqOutcomeKind)
    )]
    public CRM.Domain.Enums.HqOutcomeKind? HqOutcomeKind { get; set; }

    public string? TargetExistingTenantId { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityNullableDecimal)
    )]
    public decimal? EstimatedAmount { get; set; }

    public string CurrencyCode { get; set; } = "SAR";

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? TargetCloseDate { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityOpportunityStatus)
    )]
    public OpportunityStatus Status { get; set; }

    public string StatusName { get; set; } = string.Empty;
    public string? LossReasonCode { get; set; }
    public string? CompetitorName { get; set; }
    public string? CloseNotes { get; set; }
    public string? ApprovalEvidenceRef { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? ClosedAtUtc { get; set; }

    public string? ClosedByUserId { get; set; }
    public string? DirectCreateSource { get; set; }
    public string? DirectCreateRationale { get; set; }
    public string? ExitChecklistJson { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    public string RowVersion { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityStringList)
    )]
    public IReadOnlyList<string> MaskedFieldKeys { get; set; } = [];

    public bool IsReplay { get; set; }
    public string? PrimaryContactRole { get; set; }
    public bool SolutionFitConfirmed { get; set; }
    public string? CanonicalContactDisplayName { get; set; }
    public string? AccountDisplayName { get; set; }
    public string? PrimaryContactName { get; set; }
    public string? OwnerDisplayName { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? EnteredStageAtUtc { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityNullableDecimal)
    )]
    public decimal? DiscountPercent { get; set; }

    public string? NextStepSummary { get; set; }
}

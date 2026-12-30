using AstraFlow.Mapper;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated projection for <see cref="DTOs.Leads.CrmLeadDto"/>.
/// </summary>
public class CrmLeadDtoProjection
{
    public string Id { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? SubmissionCompanyName { get; set; }
    public string? SubmissionContactName { get; set; }
    public string? Email { get; set; }
    public string? SubmissionEmail { get; set; }
    public string? Phone { get; set; }
    public string? SubmissionPhone { get; set; }

    [AstraValueConverter(typeof(CrmLeadDtoMapper), nameof(CrmLeadDtoMapper.IdentityLeadStatus))]
    public LeadStatus Status { get; set; }

    public string StatusName { get; set; } = string.Empty;
    public string LifecycleStatus { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? SourceCode { get; set; }
    public string? SourceReference { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityNullableDecimal)
    )]
    public decimal? EstimatedValue { get; set; }

    public string Currency { get; set; } = "SAR";
    public string? Notes { get; set; }
    public string? SubmissionMessage { get; set; }
    public string? DisqualificationReason { get; set; }
    public string? DisqualificationReasonCode { get; set; }
    public string? QualificationNotes { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? QualifiedAtUtc { get; set; }

    public string? QualifiedByUserId { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? DisqualifiedAtUtc { get; set; }

    public string? ConvertedAccountId { get; set; }
    public string? ConvertedContactId { get; set; }
    public string? ConvertedOpportunityId { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? ConvertedAtUtc { get; set; }

    public string? VerifiedContactId { get; set; }
    public string OwnerUserId { get; set; } = string.Empty;
    public string? OwnerTeamId { get; set; }

    [AstraValueConverter(typeof(CrmLeadDtoMapper), nameof(CrmLeadDtoMapper.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(CrmLeadDtoMapper), nameof(CrmLeadDtoMapper.IdentityDateTime))]
    public DateTime ReceivedAtUtc { get; set; }

    public string RowVersion { get; set; } = string.Empty;

    [AstraValueConverter(typeof(CrmLeadDtoMapper), nameof(CrmLeadDtoMapper.IdentityStringList))]
    public IReadOnlyList<string> MaskedFieldKeys { get; set; } = [];

    public bool IsReplay { get; set; }
    public string? OrganizationContactId { get; set; }
    public string? PersonContactId { get; set; }
    public string? AccountId { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityQualificationDecision)
    )]
    public CRM.Domain.Enums.QualificationDecision? QualificationDecision { get; set; }

    public string StageKey { get; set; } = string.Empty;
    public string StageLabelEnSnapshot { get; set; } = string.Empty;
    public string? StageLabelArSnapshot { get; set; }

    [AstraValueConverter(
        typeof(CrmLeadDtoMapper),
        nameof(CrmLeadDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? EnteredStageAtUtc { get; set; }

    public string? CanonicalContactDisplayName { get; set; }
    public string? AccountDisplayName { get; set; }
    public string? PrimaryContactName { get; set; }
    public string? OwnerDisplayName { get; set; }
}

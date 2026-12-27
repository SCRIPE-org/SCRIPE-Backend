using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Flat lead projection model structured for zero-allocation compile-time mapping to <see cref="DTOs.Leads.CrmLeadDto"/> via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CrmLeadDtoModel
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
    public LeadStatus Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string LifecycleStatus { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? SourceCode { get; set; }
    public string? SourceReference { get; set; }
    public decimal? EstimatedValue { get; set; }
    public string Currency { get; set; } = "SAR";
    public string? Notes { get; set; }
    public string? SubmissionMessage { get; set; }
    public string? DisqualificationReason { get; set; }
    public string? DisqualificationReasonCode { get; set; }
    public string? QualificationNotes { get; set; }
    public DateTime? QualifiedAtUtc { get; set; }
    public string? QualifiedByUserId { get; set; }
    public DateTime? DisqualifiedAtUtc { get; set; }
    public string? ConvertedAccountId { get; set; }
    public string? ConvertedContactId { get; set; }
    public string? ConvertedOpportunityId { get; set; }
    public DateTime? ConvertedAtUtc { get; set; }
    public string? VerifiedContactId { get; set; }
    public string OwnerUserId { get; set; } = string.Empty;
    public string? OwnerTeamId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public IReadOnlyList<string> MaskedFieldKeys { get; set; } = [];
    public bool IsReplay { get; set; }
    public string? OrganizationContactId { get; set; }
    public string? PersonContactId { get; set; }
    public string? AccountId { get; set; }
    public CRM.Domain.Enums.QualificationDecision? QualificationDecision { get; set; }
    public string StageKey { get; set; } = string.Empty;
    public string StageLabelEnSnapshot { get; set; } = string.Empty;
    public string? StageLabelArSnapshot { get; set; }
    public DateTime? EnteredStageAtUtc { get; set; }
    public string? CanonicalContactDisplayName { get; set; }
    public string? AccountDisplayName { get; set; }
    public string? PrimaryContactName { get; set; }
    public string? OwnerDisplayName { get; set; }
}

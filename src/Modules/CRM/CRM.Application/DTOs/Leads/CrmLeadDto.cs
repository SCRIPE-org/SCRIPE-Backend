using AstraFlow.Security;
using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Data transfer object for CRM Lead records with encrypted wire IDs and Base64 RowVersion.
/// </summary>
public sealed record CrmLeadDto(
    string Id,
    string? Title,
    string? FirstName,
    string? LastName,
    string FullName,
    string? CompanyName,
    string? SubmissionCompanyName,
    string? SubmissionContactName,
    [property: AstraSensitive] string? Email,
    [property: AstraSensitive] string? SubmissionEmail,
    [property: AstraSensitive] string? Phone,
    [property: AstraSensitive] string? SubmissionPhone,
    LeadStatus Status,
    string StatusName,
    string LifecycleStatus,
    string? Source,
    string? SourceCode,
    string? SourceReference,
    decimal? EstimatedValue,
    string Currency,
    string? Notes,
    [property: AstraSensitive] string? SubmissionMessage,
    string? DisqualificationReason,
    string? DisqualificationReasonCode,
    string? QualificationNotes,
    DateTime? QualifiedAtUtc,
    string? QualifiedByUserId,
    DateTime? DisqualifiedAtUtc,
    string? ConvertedAccountId,
    string? ConvertedContactId,
    string? ConvertedOpportunityId,
    DateTime? ConvertedAtUtc,
    string? VerifiedPartyId,
    string? OwnerUserId,
    string? OwnerTeamId,
    DateTime CreatedAt,
    DateTime ReceivedAtUtc,
    string RowVersion,
    IReadOnlyList<string> MaskedFieldKeys,
    bool IsReplay = false,
    string? OrganizationPartyId = null,
    string? PersonPartyId = null,
    string? AccountId = null,
    QualificationDecision? QualificationDecision = null,
    string? StageKey = null,
    string? StageLabelEnSnapshot = null,
    string? StageLabelArSnapshot = null,
    DateTime? EnteredStageAtUtc = null,
    bool TriggerDealConversion = false
);

using CRM.Domain.Enums;

namespace CRM.Application.Leads.DTOs;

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
    string? Email,
    string? SubmissionEmail,
    string? Phone,
    string? SubmissionPhone,
    LeadStatus Status,
    string StatusName,
    string LifecycleStatus,
    string? Source,
    string? SourceCode,
    string? SourceReference,
    decimal? EstimatedValue,
    string Currency,
    string? Notes,
    string? SubmissionMessage,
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


/// <summary>
/// Request payload for creating a new CRM Lead.
/// Supports both legacy fields and D1=B submission fields.
/// </summary>
public sealed record CreateLeadRequestDto(
    string? Title = null,
    string? FirstName = null,
    string? LastName = null,
    string? SubmissionCompanyName = null,
    string? SubmissionContactName = null,
    string? CompanyName = null,
    string? Email = null,
    string? SubmissionEmail = null,
    string? Phone = null,
    string? SubmissionPhone = null,
    string? SubmissionMessage = null,
    string? Source = null,
    string? SourceCode = null,
    string? SourceReference = null,
    decimal? EstimatedValue = null,
    string? Currency = null,
    string? Notes = null,
    string? AssignedTeamId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
);

/// <summary>
/// Request payload for updating an existing CRM Lead.
/// </summary>
public sealed record UpdateLeadRequestDto(
    string? Title = null,
    string? FirstName = null,
    string? LastName = null,
    string? SubmissionCompanyName = null,
    string? SubmissionContactName = null,
    string? CompanyName = null,
    string? Email = null,
    string? SubmissionEmail = null,
    string? Phone = null,
    string? SubmissionPhone = null,
    string? SubmissionMessage = null,
    string? Source = null,
    string? SourceCode = null,
    string? SourceReference = null,
    decimal? EstimatedValue = null,
    string? Currency = null,
    string? Notes = null,
    bool MarkWorking = false,
    string ExpectedRowVersion = "",
    LeadStatus? TargetStatus = null
);

/// <summary>
/// Request payload for assigning owner/team to a CRM Lead.
/// </summary>
public sealed record AssignLeadOwnerRequestDto(
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = ""
);

/// <summary>
/// Request payload for qualifying or disqualifying a CRM Lead.
/// </summary>
public sealed record QualifyLeadRequestDto(
    QualificationDecision Decision,
    string? DisqualificationReasonCode = null,
    string? DisqualificationReason = null,
    string? QualificationNotes = null,
    string ExpectedRowVersion = ""
);

/// <summary>
/// Request payload for linking a PartyKernel Party to a CRM Lead.
/// </summary>
public sealed record LinkPartyToLeadRequestDto(
    string? OrganizationPartyId = null,
    string? PersonPartyId = null,
    string? AccountId = null,
    bool CreateMissingParties = true,
    string ExpectedRowVersion = ""
);

/// <summary>
/// Request payload for converting a qualified CRM Lead into an Opportunity.
/// </summary>
public sealed record ConvertLeadRequestDto(
    string OpportunityTitle,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? DirectCreateRationale = null,
    string ExpectedRowVersion = ""
);

/// <summary>
/// Request payload for moving a CRM Lead across dynamic workflow stages (`SCRIPE-752`).
/// </summary>
public sealed record MoveLeadStageRequestDto(
    string TargetStageKey,
    string? Reason = null,
    string? AuditNote = null,
    string? QualificationNotes = null,
    string? DisqualificationReasonCode = null,
    string ExpectedRowVersion = "",
    IReadOnlyDictionary<string, string>? CustomFields = null
);


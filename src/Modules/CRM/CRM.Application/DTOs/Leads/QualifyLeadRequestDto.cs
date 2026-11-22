using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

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

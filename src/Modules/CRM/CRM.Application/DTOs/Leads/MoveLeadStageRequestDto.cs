using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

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

namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Request payload for updating an existing commercial contact reference.
/// </summary>
public sealed record UpdateContactRequestDto(
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null
);

namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Request payload for creating a new commercial contact reference.
/// </summary>
public sealed record CreateContactRequestDto(
    string? PersonContactId = null,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? FullNameEn = null,
    string? FullNameAr = null,
    string? Email = null,
    string? Phone = null
);

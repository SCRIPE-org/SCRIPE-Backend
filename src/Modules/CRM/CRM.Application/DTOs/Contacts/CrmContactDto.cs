using AstraFlow.Security;

namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Projection DTO for a commercial CRM Contact contact reference.
/// </summary>
public sealed record CrmContactDto(
    string Id,
    string PersonContactId,
    string? PrimaryAccountId,
    string? PrimaryAccountNameEn,
    string? PrimaryAccountNameAr,
    string PersonLegalNameEn,
    string? PersonLegalNameAr,
    string? JobTitleSnapshot,
    string? DepartmentName,
    string? OwnerUserId,
    string? OwnerTeamId,
    [property: AstraSensitive] string? CommercialNotes,
    [property: AstraSensitive] string? Email,
    [property: AstraSensitive] string? Phone,
    string RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    bool IsReplay = false
);

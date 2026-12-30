namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Rich contact context DTO including parent account details and linked opportunities.
/// </summary>
public sealed record CrmContactContextDto(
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
    string? CommercialNotes,
    string? Email,
    string? Phone,
    string RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    IReadOnlyList<CrmContactOpportunityItemDto> Opportunities
);

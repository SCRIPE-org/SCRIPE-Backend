namespace CRM.Application.Contacts.DTOs;

/// <summary>
/// Projection DTO for a commercial CRM Contact party reference.
/// </summary>
public sealed record CrmContactDto(
    string Id,
    string PersonPartyId,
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
    bool IsReplay = false
);

/// <summary>
/// Rich contact context DTO including parent account details and linked opportunities.
/// </summary>
public sealed record CrmContactContextDto(
    string Id,
    string PersonPartyId,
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

/// <summary>
/// Summary DTO for an opportunity linked to a commercial contact.
/// </summary>
public sealed record CrmContactOpportunityItemDto(
    string Id,
    string Title,
    string StageKey,
    string StageLabelEn,
    string? StageLabelAr,
    string Status,
    decimal? EstimatedAmount,
    string CurrencyCode,
    DateTime? TargetCloseDate
);

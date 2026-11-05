using CRM.Domain.Enums;

namespace CRM.Application.Accounts.DTOs;

/// <summary>
/// Projection DTO for a commercial CRM Account party reference.
/// </summary>
public sealed record CrmAccountDto(
    string Id,
    string PartyId,
    PartyTypeSnapshot PartyTypeSnapshot,
    string PartyLegalNameEn,
    string? PartyLegalNameAr,
    string? CommercialTierCode,
    string? PreferredCurrencyCode,
    string? OwnerUserId,
    string? OwnerTeamId,
    string? CommercialNotes,
    int LinkedContactsCount,
    int ActiveOpportunitiesCount,
    string RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    bool IsReplay = false
);

/// <summary>
/// Comprehensive 360 overview DTO for an account including active opportunities and linked contacts.
/// </summary>
public sealed record CrmAccount360Dto(
    string Id,
    string PartyId,
    PartyTypeSnapshot PartyTypeSnapshot,
    string PartyLegalNameEn,
    string? PartyLegalNameAr,
    string? CommercialTierCode,
    string? PreferredCurrencyCode,
    string? OwnerUserId,
    string? OwnerTeamId,
    string? CommercialNotes,
    string RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    IReadOnlyList<CrmAccountContactItemDto> Contacts,
    IReadOnlyList<CrmAccountOpportunityItemDto> Opportunities
);

/// <summary>
/// Linked contact summary item within an Account 360 response.
/// </summary>
public sealed record CrmAccountContactItemDto(
    string Id,
    string PersonPartyId,
    string FullNameEn,
    string? FullNameAr,
    string? JobTitle,
    string? Department,
    string? Email,
    string? Phone
);

/// <summary>
/// Linked opportunity summary item within an Account 360 response.
/// </summary>
public sealed record CrmAccountOpportunityItemDto(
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

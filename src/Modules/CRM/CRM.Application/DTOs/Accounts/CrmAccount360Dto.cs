using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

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

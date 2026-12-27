using AstraFlow.Security;
using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Projection DTO for a commercial CRM Account contact reference.
/// </summary>
public sealed record CrmAccountDto(
    string Id,
    string CanonicalContactId,
    ContactTypeSnapshot ContactTypeSnapshot,
    string ContactLegalNameEn,
    string? ContactLegalNameAr,
    string? CommercialTierCode,
    string? PreferredCurrencyCode,
    string? OwnerUserId,
    string? OwnerTeamId,
    [property: AstraSensitive] string? CommercialNotes,
    int LinkedContactsCount,
    int ActiveOpportunitiesCount,
    string RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    bool IsReplay = false
);

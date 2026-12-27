using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Request payload for creating a new commercial account projection.
/// </summary>
public sealed record CreateAccountRequestDto(
    string? CanonicalContactId = null,
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? OrganizationNameEn = null,
    string? OrganizationNameAr = null,
    string? Email = null,
    string? Phone = null
);

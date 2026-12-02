using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Request payload for updating an existing commercial account projection.
/// </summary>
public sealed record UpdateAccountRequestDto(
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null
);

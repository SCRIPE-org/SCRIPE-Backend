using AstraFlow.Security;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Detailed API response for CRM Account queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class AccountResponse
{
    public string Id { get; set; } = string.Empty;
    public string PartyId { get; set; } = string.Empty;
    public string PartyTypeSnapshot { get; set; } = string.Empty;
    public string PartyLegalNameEn { get; set; } = string.Empty;
    public string? PartyLegalNameAr { get; set; }
    public string? CommercialTierCode { get; set; }
    public string PreferredCurrencyCode { get; set; } = "SAR";
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }

    [AstraSensitive]
    public string? CommercialNotes { get; set; }

    public int LinkedContactsCount { get; set; }
    public int ActiveOpportunitiesCount { get; set; }
    public string RowVersion { get; set; } = string.Empty;
}

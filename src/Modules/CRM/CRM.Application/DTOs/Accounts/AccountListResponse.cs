namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Compact list item API response for CRM Account queries generated via AstraFlow compile-time mapping.
/// </summary>
public class AccountListResponse
{
    public string Id { get; set; } = string.Empty;
    public string CanonicalContactId { get; set; } = string.Empty;
    public string ContactLegalNameEn { get; set; } = string.Empty;
    public string? CommercialTierCode { get; set; }
    public string PreferredCurrencyCode { get; set; } = "SAR";
    public int LinkedContactsCount { get; set; }
    public int ActiveOpportunitiesCount { get; set; }
}

namespace CRM.Application.Mapping;

/// <summary>
/// Flat Account domain model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public class CrmAccountModel
{
    public string Id { get; set; } = string.Empty;
    public string CanonicalContactId { get; set; } = string.Empty;
    public string ContactTypeSnapshot { get; set; } = string.Empty;
    public string ContactLegalNameEn { get; set; } = string.Empty;
    public string? ContactLegalNameAr { get; set; }
    public string? CommercialTierCode { get; set; }
    public string PreferredCurrencyCode { get; set; } = "SAR";
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }
    public string? CommercialNotes { get; set; }
    public int LinkedContactsCount { get; set; }
    public int ActiveOpportunitiesCount { get; set; }
    public string RowVersion { get; set; } = string.Empty;
}

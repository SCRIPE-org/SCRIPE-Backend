using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Flat operational account model structured for zero-allocation compile-time projection to <see cref="DTOs.Accounts.CrmAccountDto"/> via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CrmAccountDtoModel
{
    public string Id { get; set; } = string.Empty;
    public string CanonicalContactId { get; set; } = string.Empty;
    public ContactTypeSnapshot ContactTypeSnapshot { get; set; }
    public string ContactLegalNameEn { get; set; } = string.Empty;
    public string? ContactLegalNameAr { get; set; }
    public string? CommercialTierCode { get; set; }
    public string? PreferredCurrencyCode { get; set; }
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }
    public string? CommercialNotes { get; set; }
    public int LinkedContactsCount { get; set; }
    public int ActiveOpportunitiesCount { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsReplay { get; set; }
}

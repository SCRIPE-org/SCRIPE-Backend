using AstraFlow.Mapper;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated projection for <see cref="DTOs.Accounts.CrmAccountDto"/>.
/// </summary>
public class CrmAccountDtoProjection
{
    public string Id { get; set; } = string.Empty;
    public string PartyId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CrmAccountDtoMapper),
        nameof(CrmAccountDtoMapper.IdentityPartyTypeSnapshot)
    )]
    public PartyTypeSnapshot PartyTypeSnapshot { get; set; }

    public string PartyLegalNameEn { get; set; } = string.Empty;
    public string? PartyLegalNameAr { get; set; }
    public string? CommercialTierCode { get; set; }
    public string? PreferredCurrencyCode { get; set; }
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }
    public string? CommercialNotes { get; set; }
    public int LinkedContactsCount { get; set; }
    public int ActiveOpportunitiesCount { get; set; }
    public string RowVersion { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CrmAccountDtoMapper),
        nameof(CrmAccountDtoMapper.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(CrmAccountDtoMapper),
        nameof(CrmAccountDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    public bool IsReplay { get; set; }
}

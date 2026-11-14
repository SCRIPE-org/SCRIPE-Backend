using AstraFlow.Mapper;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated projection for <see cref="DTOs.Contacts.CrmContactDto"/>.
/// </summary>
public class CrmContactDtoProjection
{
    public string Id { get; set; } = string.Empty;
    public string PersonPartyId { get; set; } = string.Empty;
    public string? PrimaryAccountId { get; set; }
    public string? PrimaryAccountNameEn { get; set; }
    public string? PrimaryAccountNameAr { get; set; }
    public string PersonLegalNameEn { get; set; } = string.Empty;
    public string? PersonLegalNameAr { get; set; }
    public string? JobTitleSnapshot { get; set; }
    public string? DepartmentName { get; set; }
    public string? OwnerUserId { get; set; }
    public string? OwnerTeamId { get; set; }
    public string? CommercialNotes { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string RowVersion { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CrmContactDtoMapper),
        nameof(CrmContactDtoMapper.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(CrmContactDtoMapper),
        nameof(CrmContactDtoMapper.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    public bool IsReplay { get; set; }
}

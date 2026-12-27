namespace CRM.Application.Mapping;

/// <summary>
/// Flat operational contact model structured for zero-allocation compile-time projection to <see cref="DTOs.Contacts.CrmContactDto"/> via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CrmContactDtoModel
{
    public string Id { get; set; } = string.Empty;
    public string PersonContactId { get; set; } = string.Empty;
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
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsReplay { get; set; }
}

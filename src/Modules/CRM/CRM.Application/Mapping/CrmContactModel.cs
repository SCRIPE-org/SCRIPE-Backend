namespace CRM.Application.Mapping;

/// <summary>
/// Flat Contact domain model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public class CrmContactModel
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
}

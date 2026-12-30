using AstraFlow.Security;

namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Detailed API response for CRM Contact queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class ContactResponse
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

    [AstraSensitive]
    public string? CommercialNotes { get; set; }

    [AstraSensitive]
    public string? Email { get; set; }

    [AstraSensitive]
    public string? Phone { get; set; }

    public string RowVersion { get; set; } = string.Empty;
}

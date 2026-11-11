using AstraFlow.Security;

namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Compact list item API response for CRM Contact queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class ContactListResponse
{
    public string Id { get; set; } = string.Empty;
    public string PersonLegalNameEn { get; set; } = string.Empty;
    public string? JobTitleSnapshot { get; set; }
    public string? PrimaryAccountNameEn { get; set; }

    [AstraSensitive]
    public string? Email { get; set; }

    [AstraSensitive]
    public string? Phone { get; set; }
}

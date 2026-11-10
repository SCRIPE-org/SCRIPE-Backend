using AstraFlow.Security;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Detailed API response for CRM Lead queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class LeadResponse
{
    public string Id { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }

    [AstraSensitive]
    public string? Email { get; set; }

    [AstraSensitive]
    public string? Phone { get; set; }

    public string Status { get; set; } = string.Empty;
    public string? Source { get; set; }
    public decimal EstimatedValue { get; set; }
    public string Currency { get; set; } = "SAR";
    public string? Notes { get; set; }
    public string? StageKey { get; set; }
}

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Compact list item API response for CRM Opportunity queries generated via AstraFlow compile-time mapping.
/// </summary>
public class OpportunityListResponse
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string StageKey { get; set; } = string.Empty;
    public string StageLabelEnSnapshot { get; set; } = string.Empty;
    public decimal EstimatedAmount { get; set; }
    public string CurrencyCode { get; set; } = "SAR";
    public string Status { get; set; } = string.Empty;
}

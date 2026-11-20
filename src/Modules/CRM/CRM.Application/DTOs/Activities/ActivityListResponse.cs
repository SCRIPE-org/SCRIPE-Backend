using AstraFlow.Security;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Compact list item API response for CRM Sales Activity queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class ActivityListResponse
{
    public string ActivityId { get; set; } = string.Empty;
    public string ActivityKind { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;

    [AstraSensitive]
    public string? BodyText { get; set; }

    public string ActorDisplaySnapshot { get; set; } = string.Empty;
}

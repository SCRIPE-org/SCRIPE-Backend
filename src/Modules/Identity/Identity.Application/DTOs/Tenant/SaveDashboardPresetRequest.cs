namespace Identity.Application.DTOs.Tenant;

/// <summary>Request to save current dashboard settings as a new preset.</summary>
public sealed record SaveDashboardPresetRequest
{
    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = null!;

    /// <summary>Gets the descriptive summary text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the category grouping name.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the primary accent color associated with the preset or theme.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Gets the JSON array of searchable tags.</summary>
    public string? TagsJson { get; init; }
}

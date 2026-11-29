namespace Identity.Application.DTOs.Tenant;

/// <summary>Dashboard preset list item (gallery view).</summary>
public sealed record DashboardPresetListResponse
{
    /// <summary>Gets the unique identifier for the item.</summary>
    public string Id { get; init; } = null!;

    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = null!;

    /// <summary>Gets the unique URL-friendly slug identifier.</summary>
    public string Slug { get; init; } = null!;

    /// <summary>Gets the descriptive summary text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the category grouping name.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the primary accent color associated with the preset or theme.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Gets the preview image URL displayed in gallery detail views.</summary>
    public string? PreviewImageUrl { get; init; }

    /// <summary>Gets a value indicating whether the item is a protected system built-in.</summary>
    public bool IsSystem { get; init; }

    /// <summary>Gets the sort order used when rendering gallery listings.</summary>
    public int DisplayOrder { get; init; }

    /// <summary>Gets the JSON array of searchable tags.</summary>
    public string? TagsJson { get; init; }

    /// <summary>Gets the UTC timestamp when the record was created.</summary>
    public DateTime CreatedAt { get; init; }
}

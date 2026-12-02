namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Full theme detail DTO — includes ThemeDataJson for live preview.
/// </summary>
public record ThemeDetailDto : ThemeCardDto
{
    /// <summary>Gets the extended marketing or technical description shown on the theme detail view.</summary>
    public string? LongDescription { get; init; }

    /// <summary>Gets the preview image URL displayed in gallery detail views.</summary>
    public string? PreviewImageUrl { get; init; }

    /// <summary>Gets the dark-mode preview screenshot URL for the theme detail view.</summary>
    public string? PreviewDarkImageUrl { get; init; }

    /// <summary>Gets additional preview screenshot URLs showcasing theme states.</summary>
    public string[]? Screenshots { get; init; }

    /// <summary>Gets the compatible login layout identifiers JSON or comma-separated list.</summary>
    public string? CompatibleLayouts { get; init; }

    /// <summary>Gets the full serialized theme token configuration JSON payload.</summary>
    public string? ThemeDataJson { get; init; }

    /// <summary>Gets the schema version of the serialized theme JSON structure.</summary>
    public int ThemeSchemaVersion { get; init; }

    /// <summary>Gets the slug of the recommended replacement theme when deprecated.</summary>
    public string? ReplacedBySlug { get; init; }

    /// <summary>Gets the sort order used when rendering gallery listings.</summary>
    public int DisplayOrder { get; init; }
}

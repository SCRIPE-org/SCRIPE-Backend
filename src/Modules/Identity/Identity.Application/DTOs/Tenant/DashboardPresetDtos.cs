namespace Identity.Application.DTOs.Tenant;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// DASHBOARD PRESET DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Dashboard preset list item (gallery view).</summary>
/// <summary>
/// Represents the DashboardPresetListResponse type.
/// </summary>
public sealed record DashboardPresetListResponse
{
    public string Id { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string Slug { get; init; } = null!;
    public string? Description { get; init; }
    public string? Category { get; init; }
    public string? AccentColor { get; init; }
    public string? PreviewImageUrl { get; init; }
    public bool IsSystem { get; init; }
    public int DisplayOrder { get; init; }
    public string? TagsJson { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Full dashboard preset detail.</summary>
/// <summary>
/// Represents the DashboardPresetResponse type.
/// </summary>
public sealed record DashboardPresetResponse
{
    public string Id { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string Slug { get; init; } = null!;
    public string? Description { get; init; }
    public string? Category { get; init; }
    public string? ThemeDataJson { get; init; }
    public string? AccentColor { get; init; }
    public string? PreviewImageUrl { get; init; }
    public bool IsSystem { get; init; }
    public int DisplayOrder { get; init; }
    public string? TagsJson { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>Request to save current dashboard settings as a new preset.</summary>
/// <summary>
/// Represents the SaveDashboardPresetRequest type.
/// </summary>
public sealed record SaveDashboardPresetRequest
{
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Category { get; init; }
    public string? AccentColor { get; init; }
    public string? TagsJson { get; init; }
}

/// <summary>Request to apply a preset to the current tenant's dashboard settings.</summary>
/// <summary>
/// Represents the ApplyDashboardPresetRequest type.
/// </summary>
public sealed record ApplyDashboardPresetRequest
{
    public string PresetId { get; init; } = null!;
}

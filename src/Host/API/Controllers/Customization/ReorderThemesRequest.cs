namespace API.Controllers;

/// <summary>
/// Request payload for bulk reordering themes in the marketplace gallery.
/// </summary>
public sealed record ReorderThemesRequest
{
    /// <summary>
    /// Gets the mapping from theme slug to its target display order index.
    /// </summary>
    public Dictionary<string, int> SlugToDisplayOrder { get; init; } = new();
}

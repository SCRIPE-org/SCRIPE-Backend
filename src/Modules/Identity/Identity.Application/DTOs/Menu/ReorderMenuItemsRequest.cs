namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Request DTO for reordering menu items (drag-drop).
/// </summary>
public sealed record ReorderMenuItemsRequest(IReadOnlyList<ReorderItemDto> Items)
{
    /// <summary>
    /// Gets or sets the optimistic concurrency token for menu item reordering.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

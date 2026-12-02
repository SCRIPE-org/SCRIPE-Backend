namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Request DTO for reordering workspaces (drag-drop in primary rail management).
/// </summary>
public sealed record ReorderWorkspacesRequest(IReadOnlyList<WorkspaceOrderItem> Items)
{
    /// <summary>
    /// Gets or sets the optimistic concurrency token for workspace reordering.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

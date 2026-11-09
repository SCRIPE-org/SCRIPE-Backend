using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Request DTO for creating a new workspace.
/// </summary>
public sealed record CreateWorkspaceRequest(
    [Required] [MaxLength(50)] string Key,
    [Required] [MaxLength(200)] string NameEn,
    [Required] [MaxLength(200)] string NameAr,
    [MaxLength(100)] string? Icon,
    int SortOrder = 0,
    int? ColorHue = null,
    double? ColorChroma = null
);

/// <summary>
/// Request DTO for updating an existing workspace.
/// </summary>
public sealed record UpdateWorkspaceRequest(
    [Required] [MaxLength(200)] string NameEn,
    [Required] [MaxLength(200)] string NameAr,
    [MaxLength(100)] string? Icon,
    int SortOrder,
    bool IsEnabled,
    int? ColorHue,
    double? ColorChroma
)
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Request DTO for reordering workspaces (drag-drop in primary rail management).
/// </summary>
public sealed record ReorderWorkspacesRequest(IReadOnlyList<WorkspaceOrderItem> Items);

/// <summary>
/// Single workspace with its new sort order.
/// </summary>
public sealed record WorkspaceOrderItem(string Id, int SortOrder);

using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Workspace;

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
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

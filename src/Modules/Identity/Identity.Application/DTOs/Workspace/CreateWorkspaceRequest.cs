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

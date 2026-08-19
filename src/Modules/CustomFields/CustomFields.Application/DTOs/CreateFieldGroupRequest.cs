using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for creating a field group.
/// </summary>
public sealed record CreateFieldGroupRequest(
    [Required][MaxLength(100)] string EntityTypeKey,
    [Required][MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    int SortOrder,
    bool IsGlobal = false
);

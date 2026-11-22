using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for updating a field group. EntityTypeKey and tenant scope are
/// immutable and therefore not accepted here.
/// </summary>
public sealed record UpdateFieldGroupRequest(
    [Required] [MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    int SortOrder,
    byte[]? RowVersion = null
);

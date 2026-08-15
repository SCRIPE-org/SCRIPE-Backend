using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for updating a custom-field definition.
/// EntityTypeKey and Key are immutable and therefore not accepted here.
/// </summary>
public sealed record UpdateCustomFieldRequest(
    [Required][MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    [MaxLength(200)] string? PlaceholderEn,
    [MaxLength(200)] string? PlaceholderAr,
    bool IsRequired,
    [MaxLength(4000)] string? Options,
    int SortOrder,
    bool? IsActive
);

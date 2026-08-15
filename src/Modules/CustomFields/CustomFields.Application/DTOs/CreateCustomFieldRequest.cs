using System.ComponentModel.DataAnnotations;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for creating a custom-field definition.
/// </summary>
public sealed record CreateCustomFieldRequest(
    [Required][MaxLength(100)] string EntityTypeKey,
    [Required][MaxLength(100)][RegularExpression("^[a-z][a-z0-9_]*$")] string Key,
    [Required][MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    [MaxLength(200)] string? PlaceholderEn,
    [MaxLength(200)] string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    [MaxLength(4000)] string? Options,
    int SortOrder,
    bool IsGlobal = false
);

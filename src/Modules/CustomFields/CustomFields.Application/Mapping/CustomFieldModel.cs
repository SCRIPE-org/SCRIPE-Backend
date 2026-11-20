using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Mapping;

/// <summary>
/// Flat CustomField projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CustomFieldModel
{
    public string Id { get; set; } = string.Empty;
    public string EntityTypeKey { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string LabelEn { get; set; } = string.Empty;
    public string? LabelAr { get; set; }
    public string? PlaceholderEn { get; set; }
    public string? PlaceholderAr { get; set; }
    public CustomFieldValueType ValueType { get; set; }
    public bool IsRequired { get; set; }
    public string? Options { get; set; }
    public string? OptionsAr { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public ValidatorKind? ValidatorKind { get; set; }
    public string? ValidatorParam { get; set; }
    public string? FieldGroupId { get; set; }
    public FieldSensitivity Sensitivity { get; set; }
    public bool IsExportable { get; set; }
    public string? ReferenceTargetEntityTypeKey { get; set; }
    public CustomFieldScope Scope { get; set; }
    public bool IsGlobal { get; set; }
    public bool IsInherited { get; set; }
    public bool CanManage { get; set; }
}

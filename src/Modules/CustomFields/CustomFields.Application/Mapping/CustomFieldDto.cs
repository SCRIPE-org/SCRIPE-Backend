using AstraFlow.Mapper;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Domain.Entities.CustomField"/> records.
/// Uses explicit <see cref="AstraValueConverterAttribute"/> identity converters for non-primitive value types per AFM001.
/// </summary>
public sealed class CustomFieldDto
{
    public string Id { get; set; } = string.Empty;
    public string EntityTypeKey { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string LabelEn { get; set; } = string.Empty;
    public string? LabelAr { get; set; }
    public string? PlaceholderEn { get; set; }
    public string? PlaceholderAr { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentityValueType))]
    public CustomFieldValueType ValueType { get; set; }

    public bool IsRequired { get; set; }
    public string? Options { get; set; }
    public string? OptionsAr { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentityValidatorKind))]
    public ValidatorKind? ValidatorKind { get; set; }

    public string? ValidatorParam { get; set; }
    public string? FieldGroupId { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentitySensitivity))]
    public FieldSensitivity Sensitivity { get; set; }

    public bool IsExportable { get; set; }
    public string? ReferenceTargetEntityTypeKey { get; set; }

    [AstraValueConverter(typeof(CustomFieldMaps), nameof(CustomFieldMaps.IdentityScope))]
    public CustomFieldScope Scope { get; set; }

    public bool IsGlobal { get; set; }
    public bool IsInherited { get; set; }
    public bool CanManage { get; set; }
}

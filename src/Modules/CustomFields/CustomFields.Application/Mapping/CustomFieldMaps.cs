using AstraFlow.Mapper;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="CustomField"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class CustomFieldMaps
{
    /// <summary>
    /// Maps a <see cref="CustomFieldModel"/> to a <see cref="CustomFieldDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CustomFieldDto ToDto(this CustomFieldModel model);

    /// <summary>
    /// Maps a <see cref="CustomFieldModel"/> to a <see cref="CustomFieldListDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CustomFieldListDto ToListDto(this CustomFieldModel model);

    /// <summary>Identity converter for <see cref="CustomFieldValueType"/>.</summary>
    public static CustomFieldValueType IdentityValueType(CustomFieldValueType value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for nullable <see cref="ValidatorKind"/>.</summary>
    public static ValidatorKind? IdentityValidatorKind(ValidatorKind? value) => value;

    /// <summary>Identity converter for <see cref="FieldSensitivity"/>.</summary>
    public static FieldSensitivity IdentitySensitivity(FieldSensitivity value) => value;

    /// <summary>Identity converter for <see cref="CustomFieldScope"/>.</summary>
    public static CustomFieldScope IdentityScope(CustomFieldScope value) => value;

    /// <summary>
    /// Converts a domain <see cref="CustomField"/> entity into a flat <see cref="CustomFieldModel"/>.
    /// </summary>
    public static CustomFieldModel ToModel(this CustomField entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var scope = CustomFieldScopeContract.FromSource(
            entity.TenantId,
            entity.IsGloballyAvailable
        );

        return new CustomFieldModel
        {
            Id = ids.Encrypt(entity.Id),
            EntityTypeKey = entity.EntityTypeKey,
            Key = entity.Key,
            LabelEn = entity.LabelEn,
            LabelAr = entity.LabelAr,
            PlaceholderEn = entity.PlaceholderEn,
            PlaceholderAr = entity.PlaceholderAr,
            ValueType = entity.ValueType,
            IsRequired = entity.IsRequired,
            Options = entity.Options,
            OptionsAr = entity.OptionsAr,
            SortOrder = entity.SortOrder,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            ValidatorKind = entity.ValidatorKind,
            ValidatorParam = entity.ValidatorParam,
            // FieldGroupId is deliberately skipped here and patched in by GetCustomFieldByIdQueryHandler.
            FieldGroupId = null,
            Sensitivity = entity.Sensitivity,
            IsExportable = entity.IsExportable,
            ReferenceTargetEntityTypeKey = entity.ReferenceTargetEntityTypeKey,
            Scope = scope,
            IsGlobal = CustomFieldScopeContract.IsGloballyAvailable(scope),
            IsInherited = false,
            CanManage = false,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="CustomField"/> entity to <see cref="CustomFieldResponse"/> via the compile-time <see cref="ToDto"/> pipeline.
    /// </summary>
    public static CustomFieldResponse ToResponse(this CustomField entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();

        return new CustomFieldResponse(
            dto.Id,
            dto.EntityTypeKey,
            dto.Key,
            dto.LabelEn,
            dto.LabelAr,
            dto.PlaceholderEn,
            dto.PlaceholderAr,
            dto.ValueType,
            dto.IsRequired,
            dto.Options,
            dto.OptionsAr,
            dto.SortOrder,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.ValidatorKind,
            dto.ValidatorParam,
            FieldGroupId: dto.FieldGroupId,
            Sensitivity: dto.Sensitivity,
            IsExportable: dto.IsExportable,
            ReferenceTargetEntityTypeKey: dto.ReferenceTargetEntityTypeKey,
            Scope: dto.Scope,
            IsGlobal: dto.IsGlobal,
            IsInherited: dto.IsInherited,
            CanManage: dto.CanManage
        );
    }

    /// <summary>
    /// Maps a domain <see cref="CustomField"/> entity to <see cref="CustomFieldListResponse"/> via the compile-time <see cref="ToListDto"/> pipeline.
    /// </summary>
    public static CustomFieldListResponse ToListResponse(
        this CustomField entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();

        return new CustomFieldListResponse(
            dto.Id,
            dto.EntityTypeKey,
            dto.Key,
            dto.LabelEn,
            dto.LabelAr,
            dto.ValueType,
            dto.IsRequired,
            dto.SortOrder,
            dto.IsActive,
            dto.CreatedAt,
            IsGlobal: dto.IsGlobal,
            Scope: dto.Scope,
            IsInherited: dto.IsInherited,
            CanManage: dto.CanManage
        );
    }
}

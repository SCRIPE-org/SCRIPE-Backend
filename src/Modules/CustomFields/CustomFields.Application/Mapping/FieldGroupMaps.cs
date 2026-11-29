using AstraFlow.Mapper;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="FieldGroup"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class FieldGroupMaps
{
    /// <summary>
    /// Maps a <see cref="FieldGroupModel"/> to a <see cref="FieldGroupDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FieldGroupDto ToDto(this FieldGroupModel model);

    /// <summary>
    /// Converts a domain <see cref="FieldGroup"/> entity into a flat <see cref="FieldGroupModel"/>.
    /// </summary>
    public static FieldGroupModel ToModel(this FieldGroup entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new FieldGroupModel
        {
            Id = ids.Encrypt(entity.Id),
            EntityTypeKey = entity.EntityTypeKey,
            StableKey = entity.StableKey,
            LabelEn = entity.LabelEn,
            LabelAr = entity.LabelAr,
            SortOrder = entity.SortOrder,
            IsGlobal = entity.TenantId is null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="FieldGroup"/> entity to <see cref="FieldGroupDto"/> via <see cref="ToModel"/> and <see cref="ToDto"/>.
    /// </summary>
    public static FieldGroupDto ToFieldGroupDto(this FieldGroup entity, SecureIdMapper ids) =>
        entity.ToModel(ids).ToDto();

    /// <summary>
    /// Maps a domain <see cref="FieldGroup"/> entity to <see cref="FieldGroupResponse"/> via the compile-time <see cref="ToDto"/> pipeline.
    /// </summary>
    public static FieldGroupResponse ToResponse(this FieldGroup entity, SecureIdMapper ids)
    {
        var dto = entity.ToFieldGroupDto(ids);
        return new FieldGroupResponse(
            dto.Id,
            dto.EntityTypeKey,
            dto.StableKey,
            dto.LabelEn,
            dto.LabelAr,
            dto.SortOrder,
            dto.IsGlobal
        );
    }
}

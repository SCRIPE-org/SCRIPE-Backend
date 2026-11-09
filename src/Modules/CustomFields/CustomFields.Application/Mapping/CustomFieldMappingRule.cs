using AstraFlow.Mapper;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Mapping;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Explicit mapping rule for CustomField entity DTOs.
/// </summary>
public sealed class CustomFieldMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, CustomFieldResponse>(),
        ObjectMappingPair.Create<Entity, CustomFieldListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public CustomFieldMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        var scope = CustomFieldScopeContract.FromSource(
            entity.TenantId,
            entity.IsGloballyAvailable
        );

        if (destinationType == typeof(CustomFieldResponse))
        {
            return new CustomFieldResponse(
                _ids.Encrypt(entity.Id),
                entity.EntityTypeKey,
                entity.Key,
                entity.LabelEn,
                entity.LabelAr,
                entity.PlaceholderEn,
                entity.PlaceholderAr,
                entity.ValueType,
                entity.IsRequired,
                entity.Options,
                entity.OptionsAr,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.ValidatorKind,
                entity.ValidatorParam,
                // FieldGroupId is deliberately skipped here and patched in by
                // GetCustomFieldByIdQueryHandler: it lives on the FieldDefinition twin, and this
                // rule only ever sees the CustomField entity. Named explicitly so the two below do
                // not look like the same case -- they DO live on this entity, and defaulting them
                // would return Sensitivity=None and IsExportable=true for every field regardless of
                // what is stored, which an edit form would then write back as truth.
                FieldGroupId: null,
                Sensitivity: entity.Sensitivity,
                IsExportable: entity.IsExportable,
                // Read straight off the entity, like Sensitivity/IsExportable above and unlike
                // FieldGroupId: the pin lives on CustomField precisely so the value write path and the
                // values read path can both reach it without a twin lookup.
                ReferenceTargetEntityTypeKey: entity.ReferenceTargetEntityTypeKey,
                Scope: scope,
                IsGlobal: CustomFieldScopeContract.IsGloballyAvailable(scope),
                IsInherited: false,
                CanManage: false
            );
        }

        if (destinationType == typeof(CustomFieldListResponse))
        {
            return new CustomFieldListResponse(
                _ids.Encrypt(entity.Id),
                entity.EntityTypeKey,
                entity.Key,
                entity.LabelEn,
                entity.LabelAr,
                entity.ValueType,
                entity.IsRequired,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedAt,
                IsGlobal: CustomFieldScopeContract.IsGloballyAvailable(scope),
                Scope: scope,
                IsInherited: false,
                CanManage: false
            );
        }

        throw new InvalidOperationException(
            $"No CustomField mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

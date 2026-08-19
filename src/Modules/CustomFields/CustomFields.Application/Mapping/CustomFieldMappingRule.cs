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
        ObjectMappingPair.Create<Entity, CustomFieldListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public CustomFieldMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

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
                entity.ValidatorParam);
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
                entity.TenantId is null);
        }

        throw new InvalidOperationException(
            $"No CustomField mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}

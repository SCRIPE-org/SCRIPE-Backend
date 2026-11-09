using AstraFlow.Mapper;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Mapping;

using Entity = CustomFields.Domain.Entities.FieldGroup;

/// <summary>
/// Explicit mapping rule for FieldGroup entity DTOs (Wave 5 row 5.2).
/// </summary>
public sealed class FieldGroupMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, FieldGroupResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public FieldGroupMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(FieldGroupResponse))
        {
            return new FieldGroupResponse(
                _ids.Encrypt(entity.Id),
                entity.EntityTypeKey,
                entity.StableKey,
                entity.LabelEn,
                entity.LabelAr,
                entity.SortOrder,
                entity.TenantId is null
            );
        }

        throw new InvalidOperationException(
            $"No FieldGroup mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

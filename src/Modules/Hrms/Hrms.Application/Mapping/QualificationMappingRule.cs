using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.Qualification;

/// <summary>
/// Explicit mapping rule for Qualification entity DTOs.
/// </summary>
public sealed class QualificationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, QualificationResponse>(),
        ObjectMappingPair.Create<Entity, QualificationListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public QualificationMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(QualificationListResponse))
        {
            return new QualificationListResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.Title,
                entity.Institution,
                entity.AwardedOn
            );
        }

        if (destinationType == typeof(QualificationResponse))
        {
            return new QualificationResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.Title,
                entity.Institution,
                entity.AwardedOn,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Qualification mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

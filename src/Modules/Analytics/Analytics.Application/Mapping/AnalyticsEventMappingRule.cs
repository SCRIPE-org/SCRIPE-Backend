using Analytics.Application.DTOs;
using AstraFlow.Mapper;

namespace Analytics.Application.Mapping;

using Entity = Analytics.Domain.Entities.AnalyticsEvent;

/// <summary>
/// Explicit mapping rule for AnalyticsEvent read models. Encrypts the id.
/// </summary>
public sealed class AnalyticsEventMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, AnalyticsEventResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public AnalyticsEventMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(AnalyticsEventResponse))
        {
            return new AnalyticsEventResponse(
                _ids.Encrypt(entity.Id),
                entity.EventName,
                entity.SchemaVersion,
                entity.SourceModule,
                entity.SubjectEntityTypeKey,
                entity.SubjectEntityId,
                entity.ActorId,
                entity.CorrelationId,
                entity.Value,
                entity.Unit,
                entity.OccurredAt,
                entity.CreatedAt
            );
        }

        throw new InvalidOperationException(
            $"No AnalyticsEvent mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.StaffCompetency;

/// <summary>
/// Explicit mapping rule for StaffCompetency entity DTOs.
/// </summary>
public sealed class StaffCompetencyMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, StaffCompetencyResponse>(),
        ObjectMappingPair.Create<Entity, StaffCompetencyListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public StaffCompetencyMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(StaffCompetencyListResponse))
        {
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(StaffCompetencyResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No StaffCompetency mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

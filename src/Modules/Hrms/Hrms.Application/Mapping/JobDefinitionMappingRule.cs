using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.JobDefinition;

/// <summary>
/// Explicit mapping rule for JobDefinition entity DTOs.
/// </summary>
public sealed class JobDefinitionMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, JobDefinitionResponse>(),
        ObjectMappingPair.Create<Entity, JobDefinitionListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public JobDefinitionMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(JobDefinitionListResponse))
        {
            return new JobDefinitionListResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Title,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(JobDefinitionResponse))
        {
            return new JobDefinitionResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Title,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No JobDefinition mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}
